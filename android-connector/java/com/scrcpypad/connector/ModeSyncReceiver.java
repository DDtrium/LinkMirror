package com.scrcpypad.connector;

import android.content.BroadcastReceiver;
import android.content.Context;
import android.content.Intent;
import android.content.SharedPreferences;

/**
 * USB-shell-only connection mode bridge.
 * Protected in AndroidManifest.xml by android.permission.DUMP (held only by shell/root/system,
 * never by ordinary third-party apps) and reachable only over local IPC (adb shell), never LAN.
 */
public class ModeSyncReceiver extends BroadcastReceiver {
    public static final String ACTION_EXTERNAL = "com.scrcpypad.connector.MODE_SYNC";
    public static final String ACTION_INTERNAL = "com.scrcpypad.connector.INTERNAL_MODE_SYNC";

    @Override
    public void onReceive(Context context, Intent intent) {
        if (context == null || intent == null) return;
        try {
            SharedPreferences prefs = context.getSharedPreferences("scrcpypad_connector", Context.MODE_PRIVATE);
            String setMode = intent.getStringExtra("set_mode");
            if (setMode != null && setMode.trim().length() > 0) {
                String sm = setMode.trim().toLowerCase();
                String target;
                boolean preferUsb;
                if ("usb".equals(sm)) {
                    target = "usb";
                    preferUsb = true;
                } else if ("adb".equals(sm)) {
                    target = "adb";
                    preferUsb = false;
                } else {
                    target = "root";
                    preferUsb = false;
                    if ("wifi".equals(sm)) {
                        String last = prefs.getString("last_wifi_mode", "root");
                        if ("adb".equals(last)) target = "adb";
                    }
                }
                prefs.edit()
                        .putString("connection_mode", target)
                        .putBoolean("usb_prefer_wired", preferUsb)
                        .commit();
                Intent inner = new Intent(ACTION_INTERNAL);
                inner.setPackage(context.getPackageName());
                inner.putExtra("target_mode", target);
                context.sendBroadcast(inner);
                setResultCode(1);
                setResultData("ok;mode=" + target + ";preferUsb=" + (preferUsb ? "1" : "0"));
                return;
            }

            String cur = prefs.getString("connection_mode", "root");
            boolean prefUsb = prefs.getBoolean("usb_prefer_wired", false);
            if ("usb".equals(cur)) prefUsb = true;
            setResultCode(1);
            setResultData("mode=" + cur + ";preferUsb=" + (prefUsb ? "1" : "0"));
        } catch (Exception ex) {
            setResultCode(0);
        }
    }
}
