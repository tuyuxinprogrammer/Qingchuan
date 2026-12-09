package io.github.tuyuxinprogrammer.qingchuan;
import android.app.*;
import android.content.*;
import android.content.res.Configuration;
import android.graphics.*;
import android.graphics.drawable.GradientDrawable;
import android.media.*;
import android.net.Uri;
import android.os.*;
import android.provider.Settings;
import android.text.*;
import android.text.style.*;
import android.view.*;
import android.widget.*;
import org.json.*;
import java.io.File;

public class Playback extends Service {
    private static Playback self;
    private static JSONObject prefs=new JSONObject();
    private static JSONArray lines=new JSONArray();
    static volatile String status="[0,0,false]";
    private final Handler handler=new Handler(Looper.getMainLooper());
    private MediaPlayer player;
    private File temp;
    private boolean ready,foreground;
    private int length;
    private WindowManager manager;
    private WindowManager.LayoutParams params;
    private LinearLayout overlay;
    private TextView text,close;
    private String last="";
    private AudioManager audio;
    private AudioFocusRequest focus;
    private final Runnable update=new Runnable(){
        public void run(){
            if(!ready||player==null)return;
            int time=player.getCurrentPosition();
            status="["+time+","+length+","+player.isPlaying()+"]";
            if(overlay!=null)paint(time+prefs.optInt("offset"));
            handler.postDelayed(this,player.isPlaying()?60:180);
        }
    };
    public IBinder onBind(Intent i){return null;}
    public void onCreate(){
        super.onCreate();self=this;
        manager=getSystemService(WindowManager.class);audio=getSystemService(AudioManager.class);
        getSystemService(NotificationManager.class).createNotificationChannel(new NotificationChannel("song","音乐播放",NotificationManager.IMPORTANCE_LOW));
        focus=new AudioFocusRequest.Builder(AudioManager.AUDIOFOCUS_GAIN).setAudioAttributes(new AudioAttributes.Builder().setUsage(AudioAttributes.USAGE_MEDIA).build())
            .setOnAudioFocusChangeListener(change->{if(change<0&&ready&&player.isPlaying())player.pause();}).build();
        IntentFilter filter=new IntentFilter(AudioManager.ACTION_AUDIO_BECOMING_NOISY);
        if(Build.VERSION.SDK_INT>=33)registerReceiver(unplug,filter,RECEIVER_NOT_EXPORTED);else registerReceiver(unplug,filter);
    }
    private final BroadcastReceiver unplug=new BroadcastReceiver(){public void onReceive(Context c,Intent i){if(ready&&player.isPlaying())player.pause();}};
    static void load(Context c,Uri uri){
        status="[0,0,false]";
        c.startService(new Intent(c,Playback.class).setAction("load").setData(uri));
    }
    static void toggle(Context c){
        if(self==null||!self.ready)return;
        if(self.player.isPlaying()){self.player.pause();return;}
        self.notifyPlaying();
        if(self.audio.requestAudioFocus(self.focus)==AudioManager.AUDIOFOCUS_REQUEST_GRANTED)self.player.start();
    }
    static void seek(int ms){if(self!=null&&self.ready)self.player.seekTo(ms,MediaPlayer.SEEK_CLOSEST);}
    static void show(Context c){
        if(self==null||!self.ready)return;
        if(self.overlay!=null){self.hide();return;}
        if(!Settings.canDrawOverlays(c))return;
        self.notifyPlaying();self.createOverlay();
    }
    static void style(String data){
        try{prefs=new JSONObject(data);if(self!=null&&self.overlay!=null)self.decorate();}catch(Exception ignored){}
    }
    static void lyrics(String data){
        try{lines=new JSONArray(data);if(self!=null)self.last="";}catch(JSONException ignored){}
    }
    private void notifyPlaying(){
        if(foreground)return;
        int flags=PendingIntent.FLAG_IMMUTABLE|PendingIntent.FLAG_UPDATE_CURRENT;
        Notification n=new Notification.Builder(this,"song").setSmallIcon(android.R.drawable.ic_media_play)
            .setContentTitle("轻转 · 随身听").setContentText("轻触返回歌词与播放设置")
            .setContentIntent(PendingIntent.getActivity(this,0,new Intent(this,MainActivity.class),flags))
            .addAction(new Notification.Action.Builder(null,"播放 / 暂停",PendingIntent.getService(this,1,new Intent(this,Playback.class).setAction("toggle"),flags)).build())
            .addAction(new Notification.Action.Builder(null,"停止",PendingIntent.getService(this,2,new Intent(this,Playback.class).setAction("stop"),flags)).build())
            .setOngoing(true).build();
        startForeground(42,n);foreground=true;
    }
    public int onStartCommand(Intent i,int flags,int startId){
        if(i==null)return START_NOT_STICKY;
        if("stop".equals(i.getAction())){stopSelf();return START_NOT_STICKY;}
        if("toggle".equals(i.getAction())){toggle(this);return START_NOT_STICKY;}
        release();hide();
        Uri uri=i.getData();
        try{
            player=new MediaPlayer();
            player.setAudioAttributes(new AudioAttributes.Builder().setUsage(AudioAttributes.USAGE_MEDIA).setContentType(AudioAttributes.CONTENT_TYPE_MUSIC).build());
            player.setWakeMode(this,PowerManager.PARTIAL_WAKE_LOCK);
            if("file".equals(uri.getScheme())){temp=new File(uri.getPath());player.setDataSource(temp.getPath());}
            else player.setDataSource(this,uri);
            player.setOnPreparedListener(p->{if(player!=p)return;length=p.getDuration();ready=true;update.run();});
            player.setOnCompletionListener(p->{if(player==p){p.seekTo(0);audio.abandonAudioFocusRequest(focus);}});
            player.setOnErrorListener((p,a,b)->{if(player==p)fail();return true;});player.prepareAsync();
        }catch(Exception e){fail();}
        return START_NOT_STICKY;
    }
    private void fail(){release();Toast.makeText(this,"无法播放，请先转换为 MP3 或 WAV",Toast.LENGTH_LONG).show();}
    private void release(){
        ready=false;handler.removeCallbacks(update);status="[0,0,false]";
        if(player!=null){player.release();player=null;}
        audio.abandonAudioFocusRequest(focus);
        if(temp!=null){temp.delete();temp=null;}
    }
    private int dp(int x){return Math.round(x*getResources().getDisplayMetrics().density);}
    private int width(){return getResources().getDisplayMetrics().widthPixels;}
    private int height(){return getResources().getDisplayMetrics().heightPixels;}
    private void createOverlay(){
        overlay=new LinearLayout(this);overlay.setGravity(Gravity.CENTER_VERTICAL);
        overlay.setPadding(dp(12),dp(7),dp(2),dp(7));
        text=new TextView(this);text.setGravity(Gravity.CENTER);text.setTypeface(Typeface.DEFAULT_BOLD);
        text.setShadowLayer(dp(3),0,dp(1),0x99000000);text.setMaxLines(4);
        overlay.addView(text,new LinearLayout.LayoutParams(0,-2,1));
        close=new TextView(this);close.setText("×");close.setTextSize(25);close.setGravity(Gravity.CENTER);
        close.setContentDescription("关闭悬浮歌词");close.setOnClickListener(v->hide());
        overlay.addView(close,new LinearLayout.LayoutParams(dp(44),dp(44)));
        params=new WindowManager.LayoutParams(Math.min(width()-dp(20),dp(500)),-2,
            WindowManager.LayoutParams.TYPE_APPLICATION_OVERLAY,WindowManager.LayoutParams.FLAG_NOT_FOCUSABLE|WindowManager.LayoutParams.FLAG_NOT_TOUCH_MODAL,PixelFormat.TRANSLUCENT);
        params.gravity=Gravity.TOP|Gravity.LEFT;
        params.x=getPreferences().getInt("x",dp(10));params.y=getPreferences().getInt("y",height()*2/3);
        clamp();
        GestureDetector taps=new GestureDetector(this,new GestureDetector.SimpleOnGestureListener(){
            public boolean onDown(MotionEvent e){return true;}
            public boolean onDoubleTap(MotionEvent e){toggle(Playback.this);return true;}
        });
        text.setOnTouchListener(new View.OnTouchListener(){
            float startX,startY;
            public boolean onTouch(View v,MotionEvent e){
                taps.onTouchEvent(e);
                if(e.getAction()==MotionEvent.ACTION_DOWN){startX=e.getRawX()-params.x;startY=e.getRawY()-params.y;}
                if(e.getAction()==MotionEvent.ACTION_MOVE){
                    params.x=Math.round(e.getRawX()-startX);params.y=Math.round(e.getRawY()-startY);clamp();
                    if(overlay!=null)manager.updateViewLayout(overlay,params);
                }
                if(e.getAction()==MotionEvent.ACTION_UP)getPreferences().edit().putInt("x",params.x).putInt("y",params.y).apply();
                return true;
            }
        });
        decorate();
        try{manager.addView(overlay,params);}catch(RuntimeException ex){overlay=null;Toast.makeText(this,"无法显示，请检查悬浮窗权限",Toast.LENGTH_LONG).show();}
    }
    private SharedPreferences getPreferences(){return getSharedPreferences("position",0);}
    private void clamp(){
        params.x=Math.max(0,Math.min(params.x,width()-params.width));
        params.y=Math.max(0,Math.min(params.y,height()-Math.max(overlay.getHeight(),dp(92))));
    }
    public void onConfigurationChanged(Configuration c){
        super.onConfigurationChanged(c);
        if(overlay!=null){params.width=Math.min(width()-dp(20),dp(500));clamp();manager.updateViewLayout(overlay,params);}
    }
    private int color(String key,String fallback){return Color.parseColor(prefs.optString(key,fallback));}
    private void decorate(){
        text.setTextSize(prefs.optInt("size",24));text.setTextColor(color("fg","#ffffff"));close.setTextColor(text.getCurrentTextColor());
        GradientDrawable bg=new GradientDrawable();bg.setCornerRadius(dp(18));
        bg.setColor(color("bg","#0d1829"));bg.setAlpha(Math.round((100-prefs.optInt("opacity",33))*2.55f));
        overlay.setBackground(bg);last="";
    }
    private void paint(int time){
        try{
            int l=0,r=lines.length();
            while(l<r){int m=(l+r)/2;if(lines.getJSONObject(m).getInt("at")<=time)l=m+1;else r=m;}
            if(l==0){text.setText("♪");last="";return;}
            JSONObject row=lines.getJSONObject(l-1);JSONArray parts=row.getJSONArray("parts");
            String line=row.getString("text");int done=0,active=0;
            int end=l<lines.length()?lines.getJSONObject(l).getInt("at"):length;
            for(int j=0;j<parts.length();j++){
                JSONArray p=parts.getJSONArray(j);int a=p.getInt(0),b=p.getInt(1);String t=p.getString(2);
                if(b<=a)b=end;
                if(time<a)break;
                if(time>=b){done+=t.length();continue;}
                int n=t.codePointCount(0,t.length());
                if(n==0)continue;
                int idx=Math.min(n-1,(int)((long)(time-a)*n/Math.max(1,b-a)));
                int at=t.offsetByCodePoints(0,idx);done+=at;active=Character.charCount(t.codePointAt(at));break;
            }
            String key=l+"/"+done+"/"+active;if(key.equals(last))return;last=key;
            SpannableString s=new SpannableString(line);
            if(done+active>0)s.setSpan(new ForegroundColorSpan(color("accent","#63ecb2")),0,done+active,Spanned.SPAN_EXCLUSIVE_EXCLUSIVE);
            if(active>0)s.setSpan(new UnderlineSpan(),done,done+active,Spanned.SPAN_EXCLUSIVE_EXCLUSIVE);
            text.setText(s);
        }catch(Exception e){text.setText("♪");}
    }
    private void hide(){if(overlay!=null){try{manager.removeView(overlay);}catch(Exception ignored){}overlay=null;}}
    public void onDestroy(){hide();release();unregisterReceiver(unplug);self=null;super.onDestroy();}
}
