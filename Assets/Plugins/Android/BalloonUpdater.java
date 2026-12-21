package com.polemarxos.balloonsiege;

import android.app.Activity;
import android.content.ContentProvider;
import android.content.ContentValues;
import android.content.Context;
import android.content.Intent;
import android.content.pm.PackageInfo;
import android.database.Cursor;
import android.database.MatrixCursor;
import android.net.Uri;
import android.os.Build;
import android.os.ParcelFileDescriptor;
import android.provider.OpenableColumns;
import java.io.File;
import java.io.FileNotFoundException;

/**
 * In-game updates: tells the game its own version code, and hands a downloaded APK to Android's
 * installer. Also serves that one file (cache/update.apk) to the installer, so no extra library is needed.
 */
public class BalloonUpdater extends ContentProvider {
    public static final String AUTHORITY = "com.polemarxos.balloonsiege.apk";

    /** This app's version code (the build number). */
    @SuppressWarnings("deprecation")
    public static long versionCode(Context ctx) {
        try {
            PackageInfo p = ctx.getPackageManager().getPackageInfo(ctx.getPackageName(), 0);
            return Build.VERSION.SDK_INT >= 28 ? p.getLongVersionCode() : p.versionCode;
        } catch (Exception e) {
            return 0;
        }
    }

    /** Where the game saves the downloaded APK. */
    public static String apkPath(Context ctx) {
        return new File(ctx.getCacheDir(), "update.apk").getAbsolutePath();
    }

    /** Opens Android's install screen for the downloaded APK. Returns false if it could not. */
    public static boolean install(Activity act) {
        try {
            File f = new File(apkPath(act));
            if (!f.exists()) return false;
            Intent i = new Intent(Intent.ACTION_VIEW);
            i.setDataAndType(Uri.parse("content://" + AUTHORITY + "/update.apk"), "application/vnd.android.package-archive");
            i.addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION | Intent.FLAG_ACTIVITY_NEW_TASK);
            act.startActivity(i);
            return true;
        } catch (Exception e) {
            return false;
        }
    }

    // ---- the tiny file provider for update.apk ----
    @Override public boolean onCreate() { return true; }

    private File file() { return new File(getContext().getCacheDir(), "update.apk"); }

    @Override
    public ParcelFileDescriptor openFile(Uri uri, String mode) throws FileNotFoundException {
        return ParcelFileDescriptor.open(file(), ParcelFileDescriptor.MODE_READ_ONLY);
    }

    @Override public String getType(Uri uri) { return "application/vnd.android.package-archive"; }

    @Override
    public Cursor query(Uri uri, String[] projection, String selection, String[] args, String sort) {
        MatrixCursor c = new MatrixCursor(new String[] { OpenableColumns.DISPLAY_NAME, OpenableColumns.SIZE });
        c.addRow(new Object[] { "BalloonSiege-update.apk", file().length() });
        return c;
    }

    @Override public Uri insert(Uri uri, ContentValues v) { return null; }
    @Override public int delete(Uri uri, String s, String[] a) { return 0; }
    @Override public int update(Uri uri, ContentValues v, String s, String[] a) { return 0; }
}
