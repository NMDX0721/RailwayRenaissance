package com.railwayrenaissance.picker;

import android.app.Activity;
import android.app.Fragment;
import android.app.FragmentTransaction;
import android.content.Intent;
import android.net.Uri;
import android.os.Bundle;

import com.unity3d.player.UnityPlayer;

import java.io.File;
import java.io.FileOutputStream;
import java.io.InputStream;

public class TabletImagePickerBridge extends Fragment {
    private static final int REQ_PICK_IMAGE = 9421;
    private static String sReceiverGo = "TabletFilePickerReceiver";
    private static String sCallbackMethod = "OnImagePicked";

    public static void pickImage(final Activity activity, final String receiverGo, final String callbackMethod) {
        if (activity == null) {
            UnityPlayer.UnitySendMessage(receiverGo, callbackMethod, "");
            return;
        }
        sReceiverGo = receiverGo;
        sCallbackMethod = callbackMethod;

        activity.runOnUiThread(new Runnable() {
            @Override
            public void run() {
                try {
                    FragmentTransaction ft = activity.getFragmentManager().beginTransaction();
                    Fragment prev = activity.getFragmentManager().findFragmentByTag("RR_ImgPicker");
                    if (prev != null) ft.remove(prev);
                    TabletImagePickerBridge frag = new TabletImagePickerBridge();
                    ft.add(frag, "RR_ImgPicker");
                    ft.commitAllowingStateLoss();
                } catch (Throwable t) {
                    UnityPlayer.UnitySendMessage(sReceiverGo, sCallbackMethod, "");
                }
            }
        });
    }

    @Override
    public void onCreate(Bundle savedInstanceState) {
        super.onCreate(savedInstanceState);
        try {
            Intent intent = new Intent(Intent.ACTION_GET_CONTENT);
            intent.setType("image/*");
            intent.addCategory(Intent.CATEGORY_OPENABLE);
            startActivityForResult(Intent.createChooser(intent, "选择图片"), REQ_PICK_IMAGE);
        } catch (Throwable t) {
            finishWith("");
        }
    }

    @Override
    public void onActivityResult(int requestCode, int resultCode, Intent data) {
        super.onActivityResult(requestCode, resultCode, data);
        if (requestCode != REQ_PICK_IMAGE) return;

        if (resultCode != Activity.RESULT_OK || data == null || data.getData() == null) {
            finishWith("");
            return;
        }

        final Uri uri = data.getData();
        final Activity act = getActivity();
        if (act == null) {
            finishWith("");
            return;
        }

        new Thread(new Runnable() {
            @Override
            public void run() {
                String outPath = copyToCache(act, uri);
                finishWith(outPath != null ? outPath : "");
            }
        }).start();
    }

    private static String copyToCache(Activity act, Uri uri) {
        InputStream in = null;
        FileOutputStream out = null;
        try {
            in = act.getContentResolver().openInputStream(uri);
            if (in == null) return null;
            File outFile = new File(act.getCacheDir(), "picked_image_" + System.currentTimeMillis() + ".img");
            out = new FileOutputStream(outFile);
            byte[] buf = new byte[16384];
            int n;
            while ((n = in.read(buf)) > 0) {
                out.write(buf, 0, n);
            }
            out.flush();
            return outFile.getAbsolutePath();
        } catch (Throwable t) {
            return null;
        } finally {
            try { if (in != null) in.close(); } catch (Throwable ignored) {}
            try { if (out != null) out.close(); } catch (Throwable ignored) {}
        }
    }

    private void finishWith(String path) {
        try {
            Activity act = getActivity();
            if (act != null && !act.isFinishing()) {
                act.getFragmentManager().beginTransaction().remove(this).commitAllowingStateLoss();
            }
        } catch (Throwable ignored) {}
        UnityPlayer.UnitySendMessage(sReceiverGo, sCallbackMethod, path != null ? path : "");
    }
}
