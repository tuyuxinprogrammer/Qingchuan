package io.github.tuyuxinprogrammer.qingchuan;
import android.app.*;
import android.content.*;
import android.graphics.*;
import android.net.Uri;
import android.os.*;
import android.provider.*;
import android.view.*;
import android.webkit.*;
import android.widget.Toast;
import java.io.*;
import java.util.*;
import org.json.*;

public class MainActivity extends Activity {
    private static final String ORIGIN="https://appassets.androidplatform.net/";
    private WebView web;
    private ValueCallback<Uri[]> pending;
    private volatile String kind="file";
    private String choosing;
    private final Map<String,Uri> imports=new HashMap<>();
    private File saving;
    private boolean askOverlay;
    private final Bridge bridge=new Bridge();

    public void onCreate(Bundle state){
        super.onCreate(state);
        web=new WebView(this);
        setContentView(web);
        web.setOnApplyWindowInsetsListener((v,ins)->{
            v.setPadding(ins.getSystemWindowInsetLeft(),ins.getSystemWindowInsetTop(),ins.getSystemWindowInsetRight(),ins.getSystemWindowInsetBottom());
            return ins.consumeSystemWindowInsets();
        });
        WebSettings s=web.getSettings();
        s.setJavaScriptEnabled(true);s.setDomStorageEnabled(true);
        s.setAllowFileAccess(false);s.setAllowContentAccess(true);
        s.setMediaPlaybackRequiresUserGesture(false);
        web.addJavascriptInterface(bridge,"Qing");
        web.setWebViewClient(new WebViewClient(){
            public boolean shouldOverrideUrlLoading(WebView v,WebResourceRequest r){return true;}
            public WebResourceResponse shouldInterceptRequest(WebView v,WebResourceRequest r){
                String u=r.getUrl().toString();
                if(u.startsWith("https://api.mymemory.translated.net/get?") && r.getMethod().equals("GET"))return null;
                if(u.startsWith(ORIGIN)){
                    String path=r.getUrl().getPath().substring(1);
                    if(path!=null&&path.matches("(whisper/(onnx/)?)?[a-zA-Z0-9_.-]+")){
                        String type=path.endsWith(".html")?"text/html":path.endsWith(".js")?"application/javascript":path.endsWith(".wasm")?"application/wasm":path.endsWith(".css")?"text/css":path.endsWith(".png")?"image/png":"application/json";
                        try{return new WebResourceResponse(type,type.startsWith("image")||type.endsWith("wasm")||path.endsWith(".onnx")?null:"UTF-8",getAssets().open(path));}catch(IOException ignored){}
                    }
                }
                return new WebResourceResponse("text/plain","UTF-8",404,"Not found",null,new ByteArrayInputStream(new byte[0]));
            }
        });
        web.setWebChromeClient(new WebChromeClient(){
            public boolean onShowFileChooser(WebView v,ValueCallback<Uri[]> callback,FileChooserParams params){
                if(pending!=null)pending.onReceiveValue(null);
                pending=callback;choosing=kind;
                Intent i=new Intent(Intent.ACTION_OPEN_DOCUMENT).setType("song".equals(kind)?"audio/*":"*/*").addCategory(Intent.CATEGORY_OPENABLE);
                try{startActivityForResult(i,10);}catch(Exception e){pending.onReceiveValue(null);pending=null;toast("找不到系统文件选择器");}
                return true;
            }
        });
        web.loadUrl(ORIGIN+"index.html");
    }
    void toast(String text){runOnUiThread(()->Toast.makeText(this,text,Toast.LENGTH_LONG).show());}
    protected void onActivityResult(int request,int result,Intent data){
        super.onActivityResult(request,result,data);
        Uri uri=result==RESULT_OK&&data!=null?data.getData():null;
        if(request==10&&pending!=null){
            if(uri!=null&&!"content".equals(uri.getScheme()))uri=null;
            if(uri!=null)imports.put(choosing,uri);
            pending.onReceiveValue(uri==null?null:new Uri[]{uri});pending=null;
        }else if(request==11&&saving!=null){
            File file=saving;saving=null;
            if(uri==null){file.delete();return;}
            final Uri dest=uri;
            new Thread(()->{
                try(InputStream in=new FileInputStream(file);OutputStream out=getContentResolver().openOutputStream(dest,"wt")){
                    if(out==null)throw new IOException();
                    byte[] b=new byte[65536];int n;
                    while((n=in.read(b))!=-1)out.write(b,0,n);
                    out.flush();toast("文件已保存");
                }catch(Exception e){toast("保存失败，请检查可用空间");}
                finally{file.delete();}
            }).start();
        }
    }
    protected void onResume(){
        super.onResume();
        if(askOverlay){
            askOverlay=false;
            if(Settings.canDrawOverlays(this))Playback.show(this);
            else toast("请允许轻转显示在其他应用上层");
        }
    }
    protected void onDestroy(){
        bridge.abort();
        if(pending!=null)pending.onReceiveValue(null);
        if(isFinishing())stopService(new Intent(this,Playback.class));
        web.destroy();super.onDestroy();
    }
    private final class Bridge {
        File cache;FileOutputStream stream;long written;
        String name,type,mode;
        @JavascriptInterface public void picker(String id){kind=id;}
        @JavascriptInterface public void load(String id){runOnUiThread(()->{
            Uri uri=imports.get(id);if(uri!=null)Playback.load(MainActivity.this,uri);
        });}
        @JavascriptInterface public String state(){return Playback.status;}
        @JavascriptInterface public void toggle(){runOnUiThread(()->Playback.toggle(MainActivity.this));}
        @JavascriptInterface public void seek(int ms){runOnUiThread(()->Playback.seek(ms));}
        @JavascriptInterface public void style(String data){runOnUiThread(()->Playback.style(data));}
        @JavascriptInterface public void lyrics(String data){runOnUiThread(()->Playback.lyrics(data));}
        @JavascriptInterface public void overlay(){runOnUiThread(()->{
            if(Settings.canDrawOverlays(MainActivity.this)){Playback.show(MainActivity.this);return;}
            askOverlay=true;
            try{startActivity(new Intent(Settings.ACTION_MANAGE_OVERLAY_PERMISSION,Uri.parse("package:"+getPackageName())));}
            catch(Exception e){askOverlay=false;toast("请在系统设置中为轻转开启悬浮窗权限");}
        });}
        @JavascriptInterface public synchronized boolean begin(String action,String filename,String mime){
            if(stream!=null||saving!=null)return false;
            try{
                mode=action;name=filename.replaceAll("[\\p{Cntrl}/\\\\]","_");type=mime;written=0;
                cache=File.createTempFile("export-",".tmp",getCacheDir());
                stream=new FileOutputStream(cache);return true;
            }catch(IOException e){abort();return false;}
        }
        @JavascriptInterface public synchronized boolean chunk(String base64){
            try{
                byte[] bytes=android.util.Base64.decode(base64,0);
                written+=bytes.length;if(written>512L*1024*1024||stream==null)return false;
                stream.write(bytes);return true;
            }catch(Exception e){return false;}
        }
        @JavascriptInterface public synchronized void abort(){
            try{if(stream!=null)stream.close();}catch(IOException ignored){}
            if(cache!=null)cache.delete();cache=null;stream=null;
        }
        @JavascriptInterface public synchronized void end(){
            try{if(stream==null)return;stream.close();}catch(IOException e){abort();toast("写入失败");return;}
            final File f=cache;final String fn=name,mime=type;
            boolean play="play".equals(mode);stream=null;cache=null;
            runOnUiThread(()->{
                if(play){Playback.load(MainActivity.this,Uri.fromFile(f));return;}
                saving=f;
                try{startActivityForResult(new Intent(Intent.ACTION_CREATE_DOCUMENT).addCategory(Intent.CATEGORY_OPENABLE)
                    .setType(mime.isEmpty()?"application/octet-stream":mime).putExtra(Intent.EXTRA_TITLE,fn),11);}
                catch(Exception e){f.delete();saving=null;toast("无法打开系统保存窗口");}
            });
        }
    }
}
