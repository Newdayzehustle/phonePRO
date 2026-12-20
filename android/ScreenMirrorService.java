// Captures the screen using the built-in MediaProjection API and streams
// JPEG frames over a raw socket to the desktop viewer. No third-party libs.
package com.proprietary.mirror;

import android.app.*;
import android.content.Intent;
import android.graphics.*;
import android.hardware.display.DisplayManager;
import android.hardware.display.VirtualDisplay;
import android.media.MediaRouter;
import android.media.projection.MediaProjection;
import android.media.projection.MediaProjectionManager;
import android.os.*;
import android.view.WindowManager;
import java.io.*;
import java.net.*;

public class ScreenMirrorService extends Service {
    private MediaProjection projection;
    private VirtualDisplay virtualDisplay;
    private AndroidScreenImageReader reader;
    private ServerSocket server;
    private boolean running;

    @Override public int onStartCommand(Intent i, int f, int id) {
        int code = i.getIntExtra("code", -1);
        projection = ((MediaProjectionManager)
                getSystemService(MEDIA_PROJECTION_SERVICE))
                .getMediaProjection(Activity.RESULT_OK, (Intent) i.getParcelableExtra("data"));
        startServer();
        return START_NOT_STICKY;
    }

    private void startServer() {
        new Thread(() -> {
            try {
                server = new ServerSocket(5555);
                while (running || true) {
                    Socket client = server.accept();
                    new Thread(() -> handleClient(client)).start();
                }
            } catch (Exception e) { e.printStackTrace(); }
        }).start();
    }

    private void handleClient(Socket client) {
        try {
            WindowManager wm = (WindowManager) getSystemService(WINDOW_SERVICE);
            Point size = new Point(); wm.getDefaultDisplay().getRealSize(size);
            int w = size.x, h = size.y;

            virtualDisplay = projection.createVirtualDisplay("mirror", w, h, 160,
                    DisplayManager.VIRTUAL_DISPLAY_FLAG_AUTO_MIRROR, null, null, null);

            reader = new AndroidScreenImageReader(w, h, 160);
            DataOutputStream out = new DataOutputStream(
                    new BufferedOutputStream(client.getOutputStream()));

            // header: width, height
            out.writeInt(w); out.writeInt(h); out.flush();

            while (!client.isClosed()) {
                Image img = reader.acquireLatestImage();
                if (img == null) continue;
                Bitmap bmp = reader.imageToBitmap(img);
                ByteArrayOutputStream jpg = new ByteArrayOutputStream();
                bmp.compress(Bitmap.CompressFormat.JPEG, 70, jpg);
                byte[] frame = jpg.toByteArray();

                out.writeInt(frame.length);   // frame length
                out.write(frame);             // frame data
                out.flush();
                img.close();
            }
        } catch (Exception e) { e.printStackTrace(); }
    }

    @Override public void onDestroy() {
        running = false;
        if (virtualDisplay != null) virtualDisplay.release();
        if (projection != null) projection.stop();
        if (server != null) {
            try { server.close(); } catch (Exception ignored) {}
        }
        super.onDestroy();
    }

    @Override public IBinder onBind(Intent intent) { return null; }
}