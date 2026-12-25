package com.scrcpymanager.catalog;

import android.content.Context;
import android.content.Intent;
import android.content.pm.ApplicationInfo;
import android.content.pm.PackageManager;
import android.content.pm.ResolveInfo;
import android.content.res.Resources;
import android.graphics.Bitmap;
import android.graphics.Canvas;
import android.graphics.drawable.Drawable;
import android.os.Looper;

import java.io.BufferedOutputStream;
import java.io.BufferedReader;
import java.io.ByteArrayOutputStream;
import java.io.FileOutputStream;
import java.io.InputStreamReader;
import java.io.OutputStream;
import java.lang.reflect.Method;
import java.util.ArrayList;
import java.util.Collections;
import java.util.Comparator;
import java.util.HashMap;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.Map;
import java.util.zip.ZipEntry;
import java.util.zip.ZipOutputStream;

/**
 * App-process helper for LinkMirror application catalog.
 *
 * Modes:
 *   <zip>                 Full zip (catalog.tsv + icons/<index>.png) written to file.
 *   <zip> --meta          Metadata only, Base64 TSV on stdout ("APP_CATALOG_META_B64:...").
 *   <zip> --icons=p1,p2   Icons for listed packages, Base64 zip on stdout ("APP_CATALOG_ICONS_B64:...").
 *   <zip> --daemon        Long-lived stdin/stdout loop (no TCP port). Reads commands line by line:
 *                           META          -> prints "DAEMON_META <count> <base64Tsv>"
 *                           ICONS p1,p2   -> prints "DAEMON_ICONS <count> <base64Zip>"
 *                           QUIT or EOF   -> exits cleanly (zero lingering processes on disconnect).
 */
public final class AppCatalog {
    private static final int ICON_SIZE = 96;

    private static final class AppItem {
        String packageName;
        String label;
        ApplicationInfo info;
    }

    public static void main(String[] args) {
        try {
            int code = run(args);
            System.out.flush();
            System.err.flush();
            System.exit(code);
        } catch (Throwable t) {
            t.printStackTrace(System.err);
            System.out.flush();
            System.err.flush();
            System.exit(1);
        }
    }

    private static int run(String[] args) throws Exception {
        if (args == null || args.length < 1) {
            System.err.println("usage: AppCatalog <output.zip> [--meta | --icons=pkg1,pkg2 | --daemon]");
            return 2;
        }
        String outPath = args[0];
        String mode = args.length >= 2 ? args[1] : "";

        // Daemon exits on stdin EOF so the host process lifecycle owns its lifetime.
        if (mode.equals("--daemon")) {
            // Prepare minimal context before entering command loop; exits if stdin closes early.
            Context daemonContext = getSystemContext();
            PackageManager daemonPm = daemonContext.getPackageManager();
            BufferedReader br = new BufferedReader(new InputStreamReader(System.in, "UTF-8"));
            Map<String, String> labelCache = new HashMap<String, String>();
            while (true) {
                String cmd = br.readLine();
                if (cmd == null) break;
                String trimmed = cmd.trim();
                if (trimmed.length() == 0) continue;
                if (trimmed.equals("QUIT")) break;
                if (trimmed.equals("META")) {
                    List<AppItem> apps = collectApps(daemonPm, false, labelCache);
                    StringBuilder tsv = new StringBuilder();
                    tsv.append("SCRCPY_MANAGER_APP_CATALOG\t2\n");
                    for (int i = 0; i < apps.size(); i++) {
                        AppItem item = apps.get(i);
                        tsv.append(i).append('\t').append(clean(item.packageName)).append('\t').append(clean(item.label)).append('\t').append(getApkStamp(item.info)).append('\n');
                    }
                    String b64 = android.util.Base64.encodeToString(tsv.toString().getBytes("UTF-8"), android.util.Base64.NO_WRAP);
                    System.out.println("DAEMON_META " + apps.size() + " " + b64);
                    System.out.flush();
                } else if (trimmed.startsWith("ICONS ")) {
                    String csv = trimmed.substring(6);
                    String b64 = buildIconsZipBase64(daemonPm, csv);
                    int count = 0;
                    if (b64 != null && b64.length() > 0) {
                        byte[] zb = android.util.Base64.decode(b64, android.util.Base64.NO_WRAP);
                        java.util.zip.ZipInputStream zin = new java.util.zip.ZipInputStream(new java.io.ByteArrayInputStream(zb));
                        while (zin.getNextEntry() != null) count++;
                        zin.close();
                    }
                    System.out.println("DAEMON_ICONS " + count + " " + (b64 == null ? "" : b64));
                    System.out.flush();
                }
            }
            return 0;
        }

        Context context = getSystemContext();
        PackageManager pm = context.getPackageManager();

        if (mode.startsWith("--icons=")) {
            return runIconsOnly(pm, mode.substring("--icons=".length()));
        }

        if (mode.equals("--meta")) {
            List<AppItem> metaApps = collectApps(pm, false, null);
            StringBuilder tsv = new StringBuilder();
            tsv.append("SCRCPY_MANAGER_APP_CATALOG\t2\n");
            for (int i = 0; i < metaApps.size(); i++) {
                AppItem item = metaApps.get(i);
                tsv.append(i).append('\t').append(clean(item.packageName)).append('\t').append(clean(item.label)).append('\t').append(getApkStamp(item.info)).append('\n');
            }
            String b64 = android.util.Base64.encodeToString(tsv.toString().getBytes("UTF-8"), android.util.Base64.NO_WRAP);
            System.out.println("APP_CATALOG_META_B64:" + b64);
            return 0;
        }

        List<AppItem> apps = collectApps(pm, true, null);
        ZipOutputStream zip = new ZipOutputStream(new BufferedOutputStream(new FileOutputStream(outPath)));
        int iconCount = 0;
        try {
            StringBuilder tsv = new StringBuilder();
            tsv.append("SCRCPY_MANAGER_APP_CATALOG\t2\n");
            for (int i = 0; i < apps.size(); i++) {
                AppItem item = apps.get(i);
                tsv.append(i).append('\t').append(clean(item.packageName)).append('\t').append(clean(item.label)).append('\t').append(getApkStamp(item.info)).append('\n');
            }
            zip.putNextEntry(new ZipEntry("catalog.tsv"));
            zip.write(tsv.toString().getBytes("UTF-8"));
            zip.closeEntry();
            for (int i = 0; i < apps.size(); i++) {
                AppItem item = apps.get(i);
                byte[] png = renderIcon(pm, item.info);
                if (png == null) continue;
                zip.putNextEntry(new ZipEntry("icons/" + i + ".png"));
                zip.write(png);
                zip.closeEntry();
                iconCount++;
            }
            zip.finish();
        } finally {
            zip.close();
        }
        System.out.println("APP_CATALOG_OK apps=" + apps.size() + " icons=" + iconCount + " path=" + outPath);
        return 0;
    }

    private static int runIconsOnly(PackageManager pm, String csvPackages) throws Exception {
        String b64 = buildIconsZipBase64(pm, csvPackages);
        System.out.println("APP_CATALOG_ICONS_B64:" + (b64 == null ? "" : b64));
        return 0;
    }

    private static String buildIconsZipBase64(PackageManager pm, String csvPackages) throws Exception {
        String[] pkgs = (csvPackages == null ? "" : csvPackages).split(",");
        ByteArrayOutputStream buffer = new ByteArrayOutputStream();
        ZipOutputStream zip = new ZipOutputStream(new BufferedOutputStream(buffer));
        int iconCount = 0;
        try {
            for (int i = 0; i < pkgs.length; i++) {
                String pkg = pkgs[i] == null ? "" : pkgs[i].trim();
                if (pkg.length() == 0) continue;
                byte[] png = null;
                try {
                    ApplicationInfo info = pm.getApplicationInfo(pkg, 0);
                    if (info != null) png = renderIcon(pm, info);
                } catch (Throwable ignored) { }
                if (png == null) continue;
                zip.putNextEntry(new ZipEntry("icons/" + pkg + ".png"));
                zip.write(png);
                zip.closeEntry();
                iconCount++;
            }
            zip.finish();
            zip.close();
        } catch (Throwable t) {
            try { zip.close(); } catch (Throwable ignored) { }
            throw t;
        }
        return android.util.Base64.encodeToString(buffer.toByteArray(), android.util.Base64.NO_WRAP);
    }

    private static String getApkStamp(ApplicationInfo info) {
        try {
            long mtime = (info != null && info.sourceDir != null) ? new java.io.File(info.sourceDir).lastModified() : 0L;
            return "f" + mtime;
        } catch (Throwable ignored) {
            return "f0";
        }
    }

    private static String labelFor(PackageManager pm, ApplicationInfo ai, ResolveInfo ri, Map<String, String> labelCache) {
        String pkg = (ai != null && ai.packageName != null) ? ai.packageName : "";
        String cacheKey = pkg.length() > 0 ? (pkg + "@" + getApkStamp(ai)) : null;
        if (labelCache != null && cacheKey != null) {
            String hit = labelCache.get(cacheKey);
            if (hit != null) return hit;
        }
        // ResolveInfo's activityInfo.applicationInfo may omit resource fields on newer Android;
        // only on cache miss fetch full ApplicationInfo so loadLabel resolves real app labels.
        ApplicationInfo full = ai;
        try {
            if (pkg.length() > 0) {
                ApplicationInfo fetched = pm.getApplicationInfo(pkg, 0);
                if (fetched != null) full = fetched;
            }
        } catch (Throwable ignored) { }
        String label = "";
        try {
            CharSequence cs = full.loadLabel(pm);
            if (cs != null) label = cs.toString();
        } catch (Throwable ignored) { }
        if (label.length() == 0 && ri != null) {
            try {
                CharSequence cs = ri.loadLabel(pm);
                if (cs != null) label = cs.toString();
            } catch (Throwable ignored) { }
        }
        if (label.length() == 0) label = pkg.length() > 0 ? pkg : "?";
        if (labelCache != null && cacheKey != null) labelCache.put(cacheKey, label);
        return label;
    }

    private static List<AppItem> collectApps(PackageManager pm, boolean needFullInfo, Map<String, String> labelCache) throws Exception {
        LinkedHashMap<String, AppItem> byPackage = new LinkedHashMap<String, AppItem>();
        Intent launcher = new Intent(Intent.ACTION_MAIN);
        launcher.addCategory(Intent.CATEGORY_LAUNCHER);
        List<ResolveInfo> resolved = pm.queryIntentActivities(launcher, 0);
        if (resolved != null) {
            for (int i = 0; i < resolved.size(); i++) {
                ResolveInfo ri = resolved.get(i);
                if (ri == null || ri.activityInfo == null || ri.activityInfo.applicationInfo == null) continue;
                String pkg = ri.activityInfo.packageName;
                if (pkg == null || pkg.length() == 0 || byPackage.containsKey(pkg)) continue;
                ApplicationInfo ai = ri.activityInfo.applicationInfo;
                String label = labelFor(pm, ai, ri, labelCache);
                AppItem item = new AppItem();
                item.packageName = pkg;
                item.label = label;
                item.info = ai;
                byPackage.put(pkg, item);
            }
        }

        // Some OEM launchers hide an activity from queryIntentActivities even though the app
        // has a launch intent. Fill those in so no launchable app is missed (full 141 preserved).
        try {
            List<ApplicationInfo> installed = pm.getInstalledApplications(0);
            if (installed != null) {
                for (int i = 0; i < installed.size(); i++) {
                    ApplicationInfo ai = installed.get(i);
                    if (ai == null || ai.packageName == null) continue;
                    if (byPackage.containsKey(ai.packageName)) continue;
                    try {
                        if (pm.getLaunchIntentForPackage(ai.packageName) == null) continue;
                    } catch (Throwable ignored) { continue; }
                    String label = labelFor(pm, ai, null, labelCache);
                    AppItem item = new AppItem();
                    item.packageName = ai.packageName;
                    item.label = label;
                    item.info = ai;
                    byPackage.put(ai.packageName, item);
                }
            }
        } catch (Throwable ignored) { }

        List<AppItem> apps = new ArrayList<AppItem>(byPackage.values());
        if (!needFullInfo) {
            Collections.sort(apps, new Comparator<AppItem>() {
                public int compare(AppItem a, AppItem b) {
                    return a.label.compareToIgnoreCase(b.label);
                }
            });
            return apps;
        }
        for (int i = 0; i < apps.size(); i++) {
            AppItem item = apps.get(i);
            try {
                ApplicationInfo full = pm.getApplicationInfo(item.packageName, 0);
                if (full != null) {
                    item.info = full;
                    CharSequence cs = full.loadLabel(pm);
                    if (cs != null && cs.length() > 0) item.label = cs.toString();
                }
            } catch (Throwable ignored) { }
        }
        Collections.sort(apps, new Comparator<AppItem>() {
            public int compare(AppItem a, AppItem b) {
                return a.label.compareToIgnoreCase(b.label);
            }
        });
        return apps;
    }

    private static Context getSystemContext() throws Exception {
        if (Looper.myLooper() == null) {
            Looper.prepareMainLooper();
        }
        Class<?> activityThreadClass = Class.forName("android.app.ActivityThread");
        // Use full systemMain() so ResourcesManager is properly attached and loadLabel resolves
        // localized labels. In daemon mode this runs once per session, not on every refresh.
        Method systemMain = activityThreadClass.getDeclaredMethod("systemMain");
        systemMain.setAccessible(true);
        Object activityThread = systemMain.invoke(null);
        Method getSystemContext = activityThreadClass.getDeclaredMethod("getSystemContext");
        getSystemContext.setAccessible(true);
        return (Context) getSystemContext.invoke(activityThread);
    }

    private static byte[] renderIcon(PackageManager pm, ApplicationInfo info) {
        Bitmap bitmap = null;
        try {
            Drawable icon;
            try {
                Resources resources = pm.getResourcesForApplication(info);
                icon = resources.getDrawable(info.icon);
            } catch (Throwable t) {
                try {
                    icon = pm.getApplicationIcon(info);
                } catch (Throwable t2) {
                    return null;
                }
            }
            if (icon == null) return null;
            bitmap = Bitmap.createBitmap(ICON_SIZE, ICON_SIZE, Bitmap.Config.ARGB_8888);
            bitmap.eraseColor(0);
            Canvas canvas = new Canvas(bitmap);
            icon.setBounds(0, 0, ICON_SIZE, ICON_SIZE);
            icon.draw(canvas);
            ByteArrayOutputStream buf = new ByteArrayOutputStream();
            boolean ok = bitmap.compress(Bitmap.CompressFormat.PNG, 100, buf);
            if (!ok) return null;
            return buf.toByteArray();
        } catch (Throwable t) {
            return null;
        } finally {
            if (bitmap != null) {
                try { bitmap.recycle(); } catch (Throwable ignored) { }
            }
        }
    }

    private static String clean(String value) {
        if (value == null) return "";
        return value.replace('\t', ' ').replace('\r', ' ').replace('\n', ' ').trim();
    }
}
