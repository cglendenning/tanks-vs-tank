package com.tgts.treadshred;

import android.app.Activity;
import android.content.Intent;
import android.os.Bundle;

public final class TreadShredShareActivity extends Activity {
    private static final int SHARE = 1;

    public static void open(Activity game, Intent chooser) {
        game.startActivity(new Intent(game, TreadShredShareActivity.class).putExtra(Intent.EXTRA_INTENT, chooser));
    }

    @Override
    protected void onCreate(Bundle state) {
        super.onCreate(state);
        if (state == null)
            startActivityForResult(getIntent().<Intent>getParcelableExtra(Intent.EXTRA_INTENT), SHARE);
    }

    @Override
    protected void onActivityResult(int request, int result, Intent data) {
        super.onActivityResult(request, result, data);
        finish();
    }
}
