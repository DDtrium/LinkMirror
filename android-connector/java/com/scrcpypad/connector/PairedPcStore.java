package com.scrcpypad.connector;

import android.content.Context;
import android.content.SharedPreferences;

import org.json.JSONArray;
import org.json.JSONObject;

import java.util.ArrayList;
import java.util.List;

/**
 * Stores paired PC shared keys in the app's private internal SharedPreferences
 * (sandbox-protected; never exported and allowBackup=false in manifest).
 * Each key is a 32-byte random-derived key identified by a random kid; keys are
 * never transmitted over the LAN (derived independently during pairing).
 */
public final class PairedPcStore {
    private static final String PREFS_NAME = "scrcpypad_security_v1";
    private static final String KEY_PCS = "paired_pcs";
    private static final String KEY_APP_ID = "app_instance_id";

    public static final class Entry {
        public String appId = "";
        public String kid = "";
        public String keyHex = "";
        public String host = "";
    }

    private final SharedPreferences prefs;

    public PairedPcStore(Context context) {
        this.prefs = context.getApplicationContext().getSharedPreferences(PREFS_NAME, Context.MODE_PRIVATE);
    }

    public synchronized String getOrCreateAppId() {
        String existing = prefs.getString(KEY_APP_ID, "");
        if (SecureEnvelope.isHex(existing, 32)) return existing.toLowerCase();
        String fresh = SecureEnvelope.randomHex(16); // 32 hex chars
        prefs.edit().putString(KEY_APP_ID, fresh).apply();
        return fresh;
    }

    public synchronized List<Entry> list() {
        List<Entry> result = new ArrayList<Entry>();
        String raw = prefs.getString(KEY_PCS, "[]");
        try {
            JSONArray arr = new JSONArray(raw);
            for (int i = 0; i < arr.length(); i++) {
                JSONObject o = arr.optJSONObject(i);
                if (o == null) continue;
                String kid = o.optString("kid", "");
                String keyHex = o.optString("keyHex", "");
                if (!SecureEnvelope.isHex(kid, 16)) continue;
                if (SecureEnvelope.fromHex(keyHex).length != 32) continue;
                Entry e = new Entry();
                e.appId = o.optString("appId", "");
                e.kid = kid;
                e.keyHex = keyHex;
                e.host = o.optString("host", "");
                result.add(e);
            }
        } catch (Exception ignored) {
        }
        return result;
    }

    public synchronized boolean hasAny() {
        return list().size() > 0;
    }

    public synchronized Entry findByKid(String kid) {
        if (kid == null) return null;
        for (Entry e : list()) {
            if (kid.equals(e.kid)) return e;
        }
        return null;
    }

    public synchronized void upsert(Entry entry) {
        if (entry == null || !SecureEnvelope.isHex(entry.kid, 16)) return;
        List<Entry> current = list();
        List<Entry> next = new ArrayList<Entry>();
        for (Entry e : current) {
            // Same kid replaces itself; same PC host replaces old key for that PC.
            if (entry.kid.equals(e.kid)) continue;
            if (entry.host != null && entry.host.length() > 0 && entry.host.equals(e.host)) continue;
            next.add(e);
        }
        next.add(entry);
        saveList(next);
    }

    public synchronized void removeByKid(String kid) {
        if (kid == null) return;
        List<Entry> next = new ArrayList<Entry>();
        for (Entry e : list()) {
            if (!kid.equals(e.kid)) next.add(e);
        }
        saveList(next);
    }

    public synchronized void clearAll() {
        prefs.edit().remove(KEY_PCS).commit();
    }

    private void saveList(List<Entry> list) {
        JSONArray arr = new JSONArray();
        try {
            for (Entry e : list) {
                JSONObject o = new JSONObject();
                o.put("appId", e.appId);
                o.put("kid", e.kid);
                o.put("keyHex", e.keyHex);
                o.put("host", e.host);
                arr.put(o);
            }
        } catch (Exception ignored) {
        }
        prefs.edit().putString(KEY_PCS, arr.toString()).commit();
    }
}
