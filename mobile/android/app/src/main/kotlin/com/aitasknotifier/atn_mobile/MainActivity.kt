package com.aitasknotifier.atn_mobile

import android.os.Build
import io.flutter.embedding.android.FlutterActivity
import io.flutter.embedding.engine.FlutterEngine
import io.flutter.plugin.common.MethodChannel

class MainActivity : FlutterActivity() {
    override fun configureFlutterEngine(flutterEngine: FlutterEngine) {
        super.configureFlutterEngine(flutterEngine)

        // Panelde "Mobil: Pixel 7" gibi tanınabilir bir ad görünsün diye.
        MethodChannel(flutterEngine.dartExecutor.binaryMessenger, "atn/device")
            .setMethodCallHandler { call, result ->
                if (call.method == "name") result.success(Build.MODEL) else result.notImplemented()
            }
    }
}
