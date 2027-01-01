# LinkMirror 局域网控制协议与安全白皮书（v2）

> 适用版本：LinkMirror v1.2 及以上（电脑端） + 连镜助手 v1.2 及以上（安卓 App）；`PAIR2` 配对与 v2 信封格式自 v1.0 起保持兼容。
> 本文档精确描述当前源码实现（`src/SecureEnvelope.cs`、`src/ConnectorSecurity.cs`、`android-connector/java/.../SecureEnvelope.java`）。修改协议时**必须同步修改本文档**。

## 0. 关于字符串前缀的说明
品牌更名为 **LinkMirror** 后，为了不改乱已经验证过的跨语言常量和线上报文，部分**内部线协议标识**保留了历史写法（如信封前缀 `SCRCPYPAD2`、KDF 前缀 `ScrcpyPad-PSK-v1:`、内层业务报文 `SCRCPYPAD_REQUEST` 等）。它们只是协议常量，不代表对外产品名称，也不会影响安全性。

## 1. 端口与通信模型

| 角色 | 协议与端口 | 监听方 | 用途 |
| --- | --- | --- | --- |
| App UDP 服务端口 | UDP `47824`（`SO_REUSEADDR=true`） | 安卓「连镜助手」App | 接收电脑的认证查询、认证状态推送、认证回执；以及明文 `DISCOVER` 发现广播 |
| 电脑端解绑/通知接收端口 | UDP `47823`（**独占绑定** `ExclusiveAddressUse=true`、`ReuseAddress=false`） | 电脑端 LinkMirror | 接收 App 发来的加密解绑通知（`PHONE_UNPAIR`）并触发本端同步删除密钥与移出列表；`PAIR2` 配对本身不走此端口。套接字不可被子进程继承（`SetHandleInformation` 清除 `HANDLE_FLAG_INHERIT`），避免 `adb.exe`/`scrcpy.exe` 持有句柄导致主程序重启后端口被占用；绑定失败自动重试 |
| 电脑端查询套接字 | UDP 临时源端口 | 电脑端 LinkMirror | 电脑向目标 `IP:47824` 发认证 QUERY，并在超时窗口内接收 App 的认证回复 |

- **App 发起控制请求的节奏（保留原有已验证模型）**：App 按钮（整机投屏、USB 有线投屏、全屏、关闭、睡眠、关机、投屏音频切换）点击后先把 `pendingPcRequestAction` 记入内存并立即尝试触发交互；最迟在电脑下一次 `QueryConnectorState` 查询回复时，通过 `SCRCPYPAD_REQUEST` 信封捎带回电脑。电脑执行后向 App 发送 `SCRCPYPAD_ACK` 信封回执（含当前 `audio=computer|tablet|both` 档位，供 App 同步显示）。未收到 ACK 的请求会在每次查询回复中重复携带（电脑端通过内层 `seq` 去重，只执行一次并补发缓存 ACK）。
- **音频档位双向同步**：电脑端发出的 `SCRCPYPAD_PC_STATE` 状态包携带 `audio=computer|tablet|both`；无论音频是在 App 遥控页还是电脑端「画面与音频设置」里修改，另一端都会主动同步显示（App 侧收到 `PC_STATE` 后刷新卡片，电脑侧收到 `REQUEST` 后同步设置下拉框）。失败/超时时 App 自动回滚待选档位。
- **音频输出切换动作**：遥控页三档音频切换复用同一加密请求格式，对应 `action=audio_computer`（仅电脑播放）、`action=audio_tablet`（仅设备播放/电脑静音）、`action=audio_both`（两边同时播放），与既有 `seq` 去重和 ACK 回执机制完全一致；电脑端写盘并同步设置后，会自动关闭并重开该设备已打开的投屏窗口让音频设置立即生效，失败时回执 `reason=audio_failed`。
- **DISCOVER 广播只用于配对发现**：电脑每 4 秒向 `255.255.255.255:47824` 以及已知设备 IP 发送明文 `SCRCPYPAD_DISCOVER v2 port=<port> auth=1`。App 收到后**只记录 `discoveredPcIp` 用于预填配对 IP**，绝不把它当成“已连接电脑”，也不修改投屏/全屏状态。

## 2. v2 认证信封格式

### 2.1 线上格式
```
SCRCPYPAD2 <inner> | kid=<16位hex> | ts=<Unix毫秒> | nonce=<24位hex> | mac=<64位hex>
```
- `inner`：原有内层文本报文（如 `SCRCPYPAD_QUERY v1`、`SCRCPYPAD_ACK v1 ...`），要求非空且**不含换行符 `\n` / `\r`**。
- 解析方式：从右向左按固定分隔符依次切出 ` | mac=`、` | nonce=`、` | ts=`、` | kid=`，剩余部分精确还原 `inner`，因此 `inner` 中即使含空格也**无解析歧义**。

### 2.2 MAC 计算
规范化字符串（UTF-8 编码字节）：
```
v2\n<kid>\n<ts>\n<nonce>\n<inner>
```
`mac = LowerHex( HMAC-SHA256(keyBytes, canonicalBytes) )`

- `mac` 固定 64 个小写十六进制字符；比较时使用**常量时间异或比较**（防时序侧信道）。
- `kid` 标识使用的是哪把已配对密钥（每台已配对电脑一个随机 `kid`，重新配对时生成新 `kid` 替换旧条目）。

## 3. 密钥派生（KDF）

- 输入：6 位十进制配对码 `code`、16 字节随机盐 `saltBytes`（线上 `salt` 为 32 位 hex）。
- `codePrefix = UTF8("ScrcpyPad-PSK-v1:" + code)`
- `input = Concat(codePrefix, saltBytes)`
- `h = SHA256(input)`（第 1 次）
- 重复 **9,999 次**：`h = SHA256( Concat(h, input) )`（总计 **10,000 次 SHA-256**）
- 输出 `key = h`（32 字节共享密钥）。

**跨语言一致性验证**：仓库在开发阶段已用 Python（`hashlib` / `hmac` 独立参考实现）、C#（`SHA256`/`HMACSHA256`）与 Java（`MessageDigest`/`Mac`）三方跑过相同测试向量，结果逐字节相等，并验证了篡改拒绝与 Nonce 重放拒绝。选用纯字节多轮 SHA-256 而非 PBKDF2，是为了规避 .NET `Rfc2898DeriveBytes` 与 Java `PBEKeySpec` 对字符编码处理的实现差异。

## 4. 配对握手流程（`PAIR2`：手机出码、电脑输码）

> v1.0 正式公开版采用 `PAIR2` 流程：**6 位配对码由手机/平板 App 生成并出示，用户在电脑端输入**。共享密钥在两端本地独立派生，从不通过网络发送；电脑端通过 `proof` 证明它确实派生出了同一把密钥。

### 4.1 手机生成并出示配对码
- 用户在 App 顶部蓝色连接卡点击 **「配对码」** 按钮手动打开「局域网安全配对」窗口（开启网络 ADB 成功时不再自动弹窗，避免打扰；未配对设备不会被电脑自动 `adb connect`）。
- App 在内存中生成随机 **6 位十进制配对码** 与 **16 字节随机盐 `saltBytes`**，设置有效期 **5 分钟（300 秒）**、失败计数 `phonePairFails = 0`，并启动一个明文 UDP 监听处理 `PAIR2` 请求（复用 App 的 UDP `47824` 套接字）。
- 弹窗只向人展示 6 位码，不在网络上明文广播配对码。

### 4.2 电脑发送配对请求
用户在电脑「添加设备」窗口②选中该手机并输入 6 位码后，电脑打开临时 UDP 套接字，向手机的 **UDP `47824`**（目标 IP 单播 + 局域网广播）每 **700ms** 发送一次请求，总超时 **8 秒**：
```
SCRCPYPAD_PAIR2_REQ v1 code=<6位数字> nonce=<24位hex>
```
- `nonce`：本次请求电脑生成的随机 `appNonce`（24 位 hex）。
- 收到明确的 `PAIR2_ERR` 立即停止重试并显示对应原因。

### 4.3 手机校验与防爆破（在 `pairCodeLock` 锁内原子完成）
手机收到 `PAIR2_REQ` 后依次执行：
1. **来源与格式检查**：发送方 IP 必须是私有局域网 IPv4（或 `127.0.0.1`），`code` 必须为 6 位数字，`nonce` 为 16–64 位 hex；否则回 `SCRCPYPAD_PAIR2_ERR v1 reason=bad_request`。
2. **有效期检查**：当前没有活动的配对码或已超过 5 分钟 TTL，回 `reason=expired`。
3. **错误次数限制（防爆破）**：最多允许 **5 次**错误尝试：
   - 已累计错误达 5 次，回 `reason=locked`；
   - 常量时间比较不一致时 `phonePairFails++`：
     - 达到 5 次立即作废该配对码（清空内存码、置为非激活），回 `reason=locked`；
     - 未达到 5 次回 `SCRCPYPAD_PAIR2_ERR v1 reason=bad_code remaining=<剩余可试次数>`。
4. **配对码正确**：
   - 立即将 `phonePairActive = false`、清空内存中的 `phonePairCode`（**一次性使用，用一次即失效**）；
   - 用本地保存的 `code` 与 `saltBytes` 执行第 3 节 `deriveKey` 派生 32 字节共享密钥 `keyBytes`；
   - 生成新随机 `kid`（8 字节随机 hex，避开已有条目）、`replyNonce`（12 字节 hex）与 Unix 毫秒时间戳 `ts`；
   - 计算配对证明：
     ```
     proof = LowerHex( HMAC-SHA256(key, UTF8("PAIR_OK\n" + saltHex + "\n" + kid + "\n" + reqNonce + "\n" + replyNonce + "\n" + ts)) )
     ```
   - 将 `{ appId, kid, key, host = 电脑来源IP }` 写入本地 `PairedPcStore`（同一 host 已有旧记录时由 `upsert` 覆盖替换，保证重配对不产生重复条目）；
   - **Root 设备同步更新内核防火墙白名单**：调用 `ensureRootAndApplyGuard` 把这台电脑的 IP 加入 `iptables` `LM_GUARD` 链（放行该 IP，其他来源 DROP）；
   - 回送成功包到请求来源端口：
     ```
     SCRCPYPAD_PAIR2_OK v1 appId=<32hex> salt=<saltHex> kid=<kid> ts=<ts> nonce=<replyNonce> proof=<proof>
     ```

### 4.4 电脑本地派生并验证 proof（密钥不网传）
电脑收到 `PAIR2_OK` 后：
- 严格校验 `salt`（16 字节 hex）、`appId`（32 hex）、`kid`（16 hex）、`nonce` 与 `proof` 格式；
- 用用户输入的 `code` 与回包中的 `salt` **在本地独立执行 `DeriveKey`** 得到 `key`；
- 代入 `saltHex`、`kid`、**自己刚发出的 `appNonce`**、`replyNonce` 和 `ts` 独立计算 `expect`，用常量时间比较 `FixedTimeEquals(expect, proof)` 校验 `proof`；
- 只有校验通过才用 `ProtectedData.Protect`（DPAPI）加密 `key` 并写入 `trusted-devices.json`（持久化信任库）；校验失败不保存任何密钥。
- 由于 `proof` 同时绑定了电脑的 `reqNonce` 和手机的 `replyNonce`，中间人无法重放一个旧的成功回包冒充配对成功。

## 5. 日常认证消息内层字段

所有内层业务字符串都必须包在 `SCRCPYPAD2` 信封里传输（严格认证强制开启时，裸明文内层控制报文一律丢弃）：

| 方向 | 内层报文格式 | 说明 |
| --- | --- | --- |
| 电脑 → App | `SCRCPYPAD_QUERY v1` | 认证轮询查询 |
| 电脑 → App | `SCRCPYPAD_PC_REVOKE v1` | 电脑端主动解绑同步通知：电脑左栏「删除设备」或右键移除在删除本机密钥前发送；App 验签通过后删除对应 `kid` 配对密钥、清理防火墙白名单并复位连接状态；若本机已无其它已配对电脑且具备 Root 权限，还会自动关闭网络 ADB（清空 `service.adb.tcp.port` 并重启 adbd），与手动解绑行为一致（v1.1+） |
| App → 电脑 | `SCRCPYPAD_PHONE_UNPAIR v1`（发送至电脑 UDP `47823`） | App 端「断开并解除配对」主动解绑通知：App 在清除本机密钥与防火墙前预签名 10 个加密信封按间隔发出；电脑验签通过后同步删除该 `kid` 密钥、关闭会话并把设备移出列表 |
| App → 电脑 | `SCRCPYPAD_REQUEST v1 seq=<long> action=<[a-z_]+>` | 控制请求；合法 `action` 含 `open`、`open_usb`、`close`、`fullscreen_toggle`、`sleep`、`shutdown`、`audio_computer`、`audio_tablet`、`audio_both` |
| App → 电脑 | `SCRCPYPAD_STATE v1 port=<port> epoch=<epoch> active=<0\|1> usb=<0\|1> preferUsb=<0\|1> cmode=<usb\|wifi_root\|wifi_adb>` | 网络 ADB 状态、USB 数据线状态与当前连接方式同步（`cmode` 指示手机 App 选择的 Root / ADB 手动 / USB 连接方式） |
| 电脑 → App | `SCRCPYPAD_PC_LINKED v1` | 已连接通知 |
| 电脑 → App | `SCRCPYPAD_PC_STATE v1 mirror=<0\|1> fullscreen=<0\|1> viaUsb=<0\|1> audio=<computer\|tablet\|both> [preferUsb=<0\|1> cmode=<usb\|wifi>]` | 整机窗口状态、投屏音频档位与连接通道切换请求（点电脑切换按钮时带 `preferUsb`/`cmode`，手机验签后同步切换 `connectionMode`）；单独同步时也会发送仅含 `audio=<档位>` 或 `preferUsb`/`cmode` 的 `SCRCPYPAD_PC_STATE v1` |
| 电脑 → App | `SCRCPYPAD_ACK v1 seq=<long> action=<act> ok=<0\|1> mirror=<0\|1> fullscreen=<0\|1> viaUsb=<0\|1> audio=<computer\|tablet\|both> [reason=<原因>]` | 指令执行回执；`reason` 包含 `no_mirror`、`open_failed`、`no_usb`、`fullscreen_failed`、`close_failed`、`audio_failed` 等 |

- **ACK 补发的 Nonce 细节**：电脑缓存的是**内层** `ack` 字符串；重发补发时会重新调用 `WrapForDevice` 生成**新的外层 nonce**，所以能通过 App 的防重放检查，同时电脑本身靠内层 `seq` 去重不会把同一个动作执行两遍。
- **电源动作**：只有验签通过且通过严格模式/配对检查的请求才会走到 `sleep` / `shutdown` 分支；ACK 先行发送后再延迟执行（原有设计保留，确保电脑休眠前 App 能收到回执）。环境变量 `SCRCPYPAD_POWER_DRYRUN=1` 只用于开发者测试，强制只记日志不执行电源命令。

## 6. 防重放与时间窗规则（接收方共同要求）

**必须先验 HMAC 签名，通过后才写入 Nonce 缓存！** 如果反过来先查 Nonce，攻击者可以用伪造的包携带猜测的有效 Nonce 把缓存填满或抢先占用（Nonce 投毒拒绝服务）。当前实现严格遵守「先签名、后入缓存」的顺序。

- **电脑端接收**：
  1. 按 `kid` 查找信任密钥（找不到直接拒绝 `unknown_kid`）；
  2. 时间戳偏差 `|now - ts| ≤ 10 分钟`（`600,000 ms`），超出拒绝 `timestamp_out_of_range`；
  3. `HMAC` 验签（失败拒绝 `bad_signature`）；
  4. IP 归属检查：不允许把属于另一个已配对密钥的 IP 抢绑过来（失败 `ip_bound_to_other_device`）；同一密钥的设备发生 DHCP 换 IP 时自动更新记录；
  5. Nonce 缓存（容量上限 `16,000`、TTL `15 分钟`）中不存在该 `kid:nonce` 才放行，否则拒绝 `replay_nonce`。
- **App 端接收**：
  - 仅对已存在于本地 `PairedPcStore` 的 `kid` 验签（已解除配对的旧电脑立刻失效）；
  - 时间窗 `15 分钟`，参考时钟使用 `本机时间 + pcTimeOffsetMs`（每次收到合法签名包都会更新 `pcTimeOffsetMs` 偏移，因此**即使平板没联网对时、系统时钟有偏差也不会被误拒**）；
  - Nonce 缓存校验（`kid:nonce`）通过后才更新 `pcLinkedAt`、处理回执或执行指令。

## 7. 存储安全与吊销

| 平台 | 存储位置 | 保护方式 |
| --- | --- | --- |
| Windows 电脑 | `<数据目录>/trusted-devices.json` | 密钥经 `ProtectedData.Protect`（**DPAPI，CurrentUser 范围**，附加固定 entropy）加密后 Base64 存入 JSON；磁盘上不存在明文密钥；临时文件写入后原子替换 |
| 安卓 App | 私有 `SharedPreferences`（`scrcpypad_security_v1`） | 安卓应用沙箱保护，`AndroidManifest.xml` 设置 `android:allowBackup="false"` 禁止备份导出；进程关闭时释放套接字 |

- **解除配对**：任一端解除后，本端立即删除对应密钥并更新持久化文件；即使对方设备还留着旧密钥继续发包，本端也会因 `kid` 不在信任列表中直接拒绝（已在单元测试中验证 `After revoke, key rejected immediately`）。
- **电脑独占绑定**：UDP `47823` 开启 `ExclusiveAddressUse=true` 并禁用 `ReuseAddress`，防止同一台电脑上的恶意软件悄悄绑定同一端口截获或冒充配对服务。

## 8. 威胁模型与诚实的已知边界（务必阅读）

### 8.1 本机制可以防住什么
1. **同局域网陌生人伪造控制指令**（开关投屏、全屏、电源睡眠/关机）：无共享密钥无法伪造合法 HMAC，包会被丢弃（真机已实测灌包无响应、不改变按钮状态）。
2. **伪造“电脑已连接 / 整机已开”状态欺骗 App**：App 只接受已配对密钥签名的信封更新状态，伪造 `PC_LINKED` / `PC_STATE` / `ACK` 均无效。
3. **重放攻击（抓包后原样重发有效包）**：Nonce 缓存直接拒绝；`seq` 二次去重兜底。
4. **简单在线暴力猜 6 位配对码**：单个配对码最多允许 5 次错误尝试，第 5 次即作废并需手动刷新新码；配对码 5 分钟过期且配对成功一次即作废，且 `PAIR2` 只接受来自私有局域网 IPv4 的请求。

### 8.2 本机制不声称解决什么（边界）
1. **报文内容保密性（Confidentiality）**：v2 信封提供的是**认证与完整性保护**，`inner` 文本在包内是明文（外人若能在链路上嗅探 UDP，可以看到状态字段如端口/开关，但**改不了也重发不了**）。投屏画面与触控本身走的是 ADB/scrcpy 通道，并非本协议内容；若未来需要防局域网被动窃听，可在信封层再加一层 `AES-GCM`（以共享密钥派生加密子密钥），属于后续可选增强。
2. **配对窗口内的离线字典攻击**：6 位数字码本身熵较低。如果攻击者恰好在某次配对进行时抓到 `SCRCPYPAD_PAIR2_OK` 报文（包含公开 `salt` 和 `proof`），理论上可离线枚举 100 万种 6 位码 × 10,000 轮 SHA-256 去试出那次配对码——**但由于配对码在使用一次后已立即作废，离线猜出旧配对码也无法直接用它重新登录**。缓解建议：
   - 尽量在可信的家庭/个人局域网配对，或配合 USB 有线连接；
   - 不要在公开咖啡馆/机场 Wi-Fi 下做配对。
3. **ADB TCP 自身的安全边界与 Root 白名单**：ADB over TCP 是安卓原生协议，本项目的加密信封**不会加密 ADB 数据流**，ADB 本身仍依赖安卓系统 RSA 公钥（`adb_keys`）授权保护。**注意区分两套账本**：App「解除配对 / 电脑删除设备」删除的是 App 配对密钥（`kid`）与防火墙白名单，不会清空安卓系统全局的 RSA 授权文件 `/data/misc/adb/adb_keys`（因为该文件与 USB 调试共用，清空会让 USB 也重新要求授权）。为了在网络层保护 ADB 端口不被局域网陌生人探测或滥用，Root 模式下 App 使用内核 `iptables` `LM_GUARD` 白名单**只放行已配对电脑的局域网 IP**（其他来源一律 DROP），并在「断开并解除配对」时同时关闭 Root 网络 ADB 端口与系统「无线调试」开关。如果电脑曾经通过 USB 授权过这台手机（在系统 `adb_keys` 中有 RSA 公钥），那么在**无 Root 或未挂白名单**且无线调试端口开着的情况下，该已授权电脑仍可凭系统 RSA 授权直连 ADB——这是 Android 原生调试设计，不属 App 配对密钥泄露。**自 v1.1 起**：电脑端扫描与后台轮询对未配对设备只做纯 TCP 端口探测（`ProbeTcpOnly`），绝不自动执行 `adb connect`；电脑端删除设备与手机端解绑均会断开底层 ADB，手机端在无其它已配对电脑且 Root 可用时会自动关闭网络 ADB（5555）。
4. **已 Root 安卓设备上的本机恶意 Root 软件**：如果攻击者已经在你的平板上拿到了 Root 权限，它可以读取 App 私有目录里的密钥。本机制防的是**局域网内其他主机**的远程盗用，不防本机已被 Root 完全控制的场景。
