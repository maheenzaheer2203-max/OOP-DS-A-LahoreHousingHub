using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
#if WEBVIEW2_AVAILABLE
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
#endif

namespace HousingHub;

internal sealed partial class MainForm
{
    private static string GoogleMapApiSessionKey=Environment.GetEnvironmentVariable("HOUSINGHUB_GOOGLE_MAPS_KEY")?.Trim()??"";
    private static string GoogleMapId=Environment.GetEnvironmentVariable("HOUSINGHUB_GOOGLE_MAP_ID")?.Trim()??"DEMO_MAP_ID";
    private static string GoogleCoordinates(double lat,double lon)=>lat.ToString("0.000000",CultureInfo.InvariantCulture)+","+lon.ToString("0.000000",CultureInfo.InvariantCulture);
    private static string GoogleMapUrl(double lat,double lon,int zoom=12,string type="roadmap")=>
        "https://www.google.com/maps/@?api=1&map_action=map&center="+Uri.EscapeDataString(GoogleCoordinates(lat,lon))+"&zoom="+zoom+"&basemap="+Uri.EscapeDataString(type);
    private static string GooglePinUrl(BuyerProperty p){var loc=DemoLocation(p);return "https://www.google.com/maps/search/?api=1&query="+Uri.EscapeDataString(GoogleCoordinates(loc.Lat,loc.Lon));}
    private static void OpenGoogleUrl(string url)
    {
        try
        {
            // Windows opens the genuine Google Maps page using the default browser.
            Process.Start(new ProcessStartInfo(url){UseShellExecute=true});
        }
        catch(System.ComponentModel.Win32Exception)
        {
            MessageBox.Show("Windows could not open Google Maps from this preview. Run the application normally from Visual Studio or File Explorer and try again.","Google Maps",MessageBoxButtons.OK,MessageBoxIcon.Information);
        }
        catch(Exception)
        {
            MessageBox.Show("Google Maps could not open. Please check your browser and try again.","Google Maps",MessageBoxButtons.OK,MessageBoxIcon.Information);
        }
    }

    private sealed class GoogleBuyerMapPanel:UserControl
    {
        private readonly BuyerProperty[] properties;
        private readonly Action<BuyerProperty> selected;
        private readonly OfflinePinMap offline;
        private readonly Panel canvas;
        private readonly Label connectionMessage;
        private readonly bool googleOnly;


        private readonly Label status;
        private BuyerProperty? focused;
        private string mapType="roadmap";
        private int zoom=12;
        private bool wantOffline,fullApi,ready,preferKey=true;
        private readonly System.Windows.Forms.Timer timeout=new(){Interval=16000};
#if WEBVIEW2_AVAILABLE
        private WebView2? browser;
        private bool initialized,starting;
        private const string Host="maps.housinghub.local";
        private const string ApiPage="https://"+Host+"/map.html";
#endif
        public GoogleBuyerMapPanel(BuyerProperty[] rows,Action<BuyerProperty> selection,bool googleOnly=false)
        {
            properties=rows;selected=selection;this.googleOnly=googleOnly;Dock=DockStyle.Fill;Margin=Padding.Empty;BackColor=Color.White;
            var root=LuxuryTheme.Rows(49,34,0);root.BackColor=Color.White;Controls.Add(root);
            var controls=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false,AutoScroll=true,Padding=new Padding(6,4,3,1),Margin=Padding.Empty};
            root.Controls.Add(controls,0,0);
            controls.Controls.Add(MapButton("Live map",()=>{wantOffline=false;preferKey=GoogleMapApiSessionKey.Length>0;OpenGoogle();}));
            controls.Controls.Add(MapButton("Street",()=>ChangeType("roadmap")));
            controls.Controls.Add(MapButton("Satellite",()=>ChangeType("satellite")));
            controls.Controls.Add(MapButton("Terrain",()=>ChangeType("terrain")));
            controls.Controls.Add(MapButton("Zoom +",()=>Zoom(1.25f))); controls.Controls.Add(MapButton("Zoom -",()=>Zoom(.8f)));
            controls.Controls.Add(MapButton("Offline reference",()=>{wantOffline=true;Fallback("Offline reference · approximate neighborhood locations · no live Google Maps data.");}));
            controls.Controls.Add(MapButton("Open Google Maps",()=>OpenGoogleUrl(CurrentUrl()),true));
            status=LightText("Connecting to Google Maps…",10,false,false,SearchMuted);status.Padding=new Padding(8,0,0,0);root.Controls.Add(status,0,1);
            canvas=new Panel{Dock=DockStyle.Fill,Margin=Padding.Empty,BackColor=Color.FromArgb(237,240,229)};root.Controls.Add(canvas,0,2);
                        offline=new OfflinePinMap(rows,selection);canvas.Controls.Add(offline);
            connectionMessage=LightText("Connecting to Google Maps...",13,true,false,SearchMuted);connectionMessage.BackColor=Color.White;connectionMessage.TextAlign=ContentAlignment.MiddleCenter;connectionMessage.Visible=googleOnly;canvas.Controls.Add(connectionMessage);if(googleOnly){offline.Visible=false;connectionMessage.BringToFront();}
            timeout.Tick+=(_,_)=>{timeout.Stop();if(!ready&&!wantOffline)Fallback("Google Maps could not connect. Retry above or open it in your browser.");};
            Disposed+=(_,_)=>{timeout.Stop();timeout.Dispose();};
            Load+=(_,_)=>{if(!wantOffline)OpenGoogle();};
        }
        [Conditional("DEBUG")]
        private static void RecordMapStatus(string text)
        {
            try{File.AppendAllText(Path.Combine(AppContext.BaseDirectory,"google-map-preview.log"),DateTime.Now.ToString("HH:mm:ss")+" "+text+Environment.NewLine);}catch{}
        }
        private static Button MapButton(string text,Action action,bool primary=false)
        {
            var b=new Button{Text=text,AutoSize=true,Height=32,MinimumSize=new Size(64,32),Padding=new Padding(7,0,7,0),Margin=new Padding(0,0,5,0),Font=new Font("Segoe UI",9,FontStyle.Bold),FlatStyle=FlatStyle.Flat,BackColor=primary?Color.FromArgb(8,112,82):Color.White,ForeColor=primary?Color.White:SearchInk,Cursor=Cursors.Hand};
            b.FlatAppearance.BorderColor=Color.FromArgb(197,215,205);b.Click+=(_,_)=>action();return b;
        }
        private string CurrentUrl()=>focused==null?GoogleMapUrl(31.46,74.32,zoom,mapType):GooglePinUrl(focused);
        private void Fallback(string reason)
        {
            ready=false;timeout.Stop();if(IsDisposed)return;
            bool manualOffline=wantOffline;
            wantOffline=true;
            RecordMapStatus(reason);
#if WEBVIEW2_AVAILABLE
            if(browser!=null)browser.Visible=false;
#endif
            if(googleOnly&&!manualOffline){
                status.Text="Google Maps unavailable in this desktop connection.";
                offline.Visible=false;
                connectionMessage.Text="Google Maps could not connect.\n\nChoose Open Google Maps to view the real map, or select Live map to retry.";
                connectionMessage.Visible=true;connectionMessage.BringToFront();
                return;
            }
            connectionMessage.Visible=false;
            status.Text="Offline reference | Approximate neighborhood locations.";
            offline.Visible=true;offline.BringToFront();
        }
        private void ShowLoading()
        {
            if(googleOnly){offline.Visible=false;connectionMessage.Text="Connecting to Google Maps...";connectionMessage.Visible=true;connectionMessage.BringToFront();}
            else {connectionMessage.Visible=false;offline.Visible=true;offline.BringToFront();}
        }
        private void Live(string text){if(IsDisposed||Disposing||wantOffline)return;ready=true;timeout.Stop();status.Text=text;RecordMapStatus(text);
#if WEBVIEW2_AVAILABLE
            connectionMessage.Visible=false;offline.Visible=false;if(browser!=null){browser.Visible=true;browser.BringToFront();}
#endif
        }
#if WEBVIEW2_AVAILABLE
        private bool Allowed(string url)
        {
            if(!Uri.TryCreate(url,UriKind.Absolute,out var u))return false;
            return u.Scheme=="https"&&(u.Host==Host||u.Host=="google.com"||u.Host.EndsWith(".google.com",StringComparison.OrdinalIgnoreCase)||u.Host=="google.com.pk"||u.Host.EndsWith(".google.com.pk",StringComparison.OrdinalIgnoreCase));
        }
        private async void OpenGoogle()
        {
            if(IsDisposed||Disposing||wantOffline)return;
            try{
                if(!initialized){
                    if(starting)return;starting=true;timeout.Stop();timeout.Start();
                    status.Text="Connecting to Google Maps…";
                    browser=new WebView2{Dock=DockStyle.Fill,Margin=Padding.Empty};canvas.Controls.Add(browser);ShowLoading();
                    var env=await CoreWebView2Environment.CreateAsync(userDataFolder:Path.Combine(AppContext.BaseDirectory,"GoogleMapsWebViewCache"));
                    if(IsDisposed)return;
                    await browser.EnsureCoreWebView2Async(env);
                    if(IsDisposed)return;
                    var core=browser.CoreWebView2;
                    core.Settings.AreDevToolsEnabled=false;core.Settings.AreDefaultContextMenusEnabled=false;core.Settings.IsStatusBarEnabled=false;
                    string folder=Path.Combine(AppContext.BaseDirectory,"GoogleMapsHost");Directory.CreateDirectory(folder);
                    File.WriteAllText(Path.Combine(folder,"map.html"),GoogleMapHtml);
                    core.SetVirtualHostNameToFolderMapping(Host,folder,CoreWebView2HostResourceAccessKind.DenyCors);
                    core.NavigationStarting+=(_,e)=>{if(e.Uri!="about:blank"&&!Allowed(e.Uri))e.Cancel=true;};
                    core.NewWindowRequested+=(_,e)=>{e.Handled=true;if(Allowed(e.Uri))OpenGoogleUrl(e.Uri);};
                    core.NavigationCompleted+=async (_,e)=>{
                        if(IsDisposed||Disposing||wantOffline)return;
                        if(!e.IsSuccess){RecordMapStatus("Navigation error: "+e.WebErrorStatus);Fallback("Google Maps could not connect. Check internet access or use Open in browser.");return;}
                        if(fullApi&&browser.Source?.Host==Host){
                            try{var payload=JsonSerializer.Serialize(new{key=GoogleMapApiSessionKey,mapId=GoogleMapId,groups=MapGroups(),selected=focused?.Id??0,type=mapType,zoom});
                            await browser.ExecuteScriptAsync("window.initializeGoogleMap("+payload+")");}catch{Fallback("Google Maps API could not start. Check your key and retry.");}
                        }else if(!fullApi&&browser.Source!=null&&browser.Source.Host.Contains("google.",StringComparison.OrdinalIgnoreCase)){
                            Live("Google Maps | Select a property to locate its approximate pin.");
                        }
                    };
                    core.WebMessageReceived+=(_,e)=>{
                        if(IsDisposed||wantOffline||!fullApi||!e.Source.StartsWith(ApiPage,StringComparison.OrdinalIgnoreCase))return;
                        string message;try{message=e.TryGetWebMessageAsString();}catch{return;}
                        if(message=="ready"){Live("Google Maps · "+properties.Length+" listings · click a marker to view the property.");if(focused!=null)Run("window.focusProperty("+focused.Id+")");}
                        else if(message=="error")Fallback("Google Maps API failed. Check your API key, restrictions, billing or network.");
                        else if(message.StartsWith("select:",StringComparison.Ordinal)&&int.TryParse(message[7..],out int id)){var p=properties.FirstOrDefault(x=>x.Id==id);if(p!=null)selected(p);}
                    };
                    initialized=true;starting=false;
                }
                if(wantOffline||IsDisposed)return;
                ready=false;fullApi=preferKey&&GoogleMapApiSessionKey.Length>0;status.Text=fullApi?"Loading interactive Google property map…":"Opening Google Maps…";
                browser!.Visible=true;ShowLoading();timeout.Stop();timeout.Start();
                if(fullApi)browser!.CoreWebView2.Navigate(ApiPage+"?v="+DateTime.UtcNow.Ticks);
                else NavigateGoogleWeb();
            }catch(Exception ex){starting=false;RecordMapStatus("WebView2 startup failure: "+ex.GetType().Name+" (0x"+ex.HResult.ToString("X8")+")");Fallback("Google Maps could not start. Open in browser or retry.");}
        }
        private object MapGroups()=>properties.GroupBy(p=>p.Scheme).Select(g=>{
            var center=BuyerNeighborhoods.TryGetValue(g.Key,out var c)?c:DemoLocation(g.First());
            return new{scheme=g.Key,lat=center.Item1,lon=center.Item2,items=g.Select(p=>{var q=DemoLocation(p);return new{id=p.Id,title=p.Title,price=p.Price,area=p.Area,type=p.Type,lat=q.Lat,lon=q.Lon};}).ToArray()};
        }).ToArray();
        private void NavigateGoogleWeb()
        {
            if(browser?.CoreWebView2==null)return;
            // This is an official Maps URL in a top-level browser surface, not a
            // scraped map image or a fabricated Google interface.
            var url=focused==null?GoogleMapUrl(31.46,74.32,zoom,mapType):GooglePinUrl(focused);
            browser.CoreWebView2.Navigate(url);
        }
        private async void Run(string script){try{if(browser?.CoreWebView2!=null&&browser.Source?.Host==Host)await browser.ExecuteScriptAsync(script);}catch{}}
#else
        private void OpenGoogle()=>Fallback("Google Maps needs WebView2 in this build. Choose Open in browser.");
#endif
        public void FocusProperty(BuyerProperty p)
        {
            focused=p;offline.FocusProperty(p);zoom=16;
#if WEBVIEW2_AVAILABLE
            if(!wantOffline&&initialized){
                if(fullApi&&ready)Run("window.focusProperty("+p.Id+")");
                else if(!fullApi)NavigateGoogleWeb();
            }
#endif
        }
        private void ChangeType(string type)
        {
            mapType=type;wantOffline=false;
#if WEBVIEW2_AVAILABLE
            if(initialized&&ready){
                if(fullApi)Run("window.changeType("+JsonSerializer.Serialize(type)+")");
                else{var c=focused==null?(31.46,74.32):DemoLocation(focused);browser!.CoreWebView2.Navigate(GoogleMapUrl(c.Item1,c.Item2,zoom,type));}
                return;
            }
#endif
            OpenGoogle();
        }
        public void Zoom(float factor)
        {
            zoom=Math.Clamp(zoom+(factor>1?1:-1),3,21);
#if WEBVIEW2_AVAILABLE
            if(ready&&!wantOffline){if(fullApi)Run("window.changeZoom("+(factor>1?1:-1)+")");else{var c=focused==null?(31.46,74.32):DemoLocation(focused);browser!.CoreWebView2.Navigate(GoogleMapUrl(c.Item1,c.Item2,zoom,mapType));}return;}
#endif
            offline.Zoom(factor);
        }
        public void Reset()
        {
            focused=null;zoom=12;offline.Reset();
#if WEBVIEW2_AVAILABLE
            if(ready&&!wantOffline){if(fullApi)Run("window.fitProperties()");else NavigateGoogleWeb();}
#endif
        }

#if WEBVIEW2_AVAILABLE
        private const string GoogleMapHtml="""
<!doctype html><html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>Lahore Housing Hub map</title>
<style>
html,body,#map{height:100%;width:100%;margin:0;padding:0;background:#e8efe8;font-family:Segoe UI,Arial,sans-serif}
.marker{color:white;background:#087052;border:2px solid white;box-shadow:0 3px 9px #173e3d66;border-radius:18px;padding:6px 11px;font-size:12px;font-weight:700;white-space:nowrap;cursor:pointer}
.marker.selected{background:#233b39;border-color:#e5b85d;transform:scale(1.12)}
.marker.cluster{background:#125f48;font-size:15px;padding:10px 14px}
[id="loading"]{position:absolute;top:50%;left:50%;transform:translate(-50%,-50%);color:#24493a;background:#fff;padding:15px 20px;border-radius:9px;box-shadow:0 2px 12px #142d2929}
</style></head><body><div id="map"></div><div id="loading">Connecting to Google Maps…</div>
<script>
let map,AdvancedMarkerElement,groups=[],markers=[],selectedId=0,config;
const post=m=>window.chrome?.webview?.postMessage(m);
window.gm_authFailure=()=>post("error");
window.initializeGoogleMap=p=>{
 config=p;groups=p.groups;selectedId=p.selected;
 const s=document.createElement("script");
 s.src="https://maps.googleapis.com/maps/api/js?key="+encodeURIComponent(p.key)+"&v=weekly&loading=async&callback=googleMapReady";
 s.async=true;s.onerror=()=>post("error");document.head.append(s);
};
window.googleMapReady=async()=>{
 try{
   const {Map}=await google.maps.importLibrary("maps");
   ({AdvancedMarkerElement}=await google.maps.importLibrary("marker"));
   map=new Map(document.getElementById("map"),{center:{lat:31.46,lng:74.32},zoom:config.zoom||12,mapId:config.mapId,mapTypeId:config.type||"roadmap",mapTypeControl:true,fullscreenControl:true,streetViewControl:true,zoomControl:true,gestureHandling:"greedy"});
   document.getElementById("loading").style.display="none";
   map.addListener("zoom_changed",renderMarkers);
   map.addListener("idle",renderMarkers);map.addListener("tilesloaded",()=>{if(!readyPosted){readyPosted=true;post("ready")}});
   if(selectedId)window.focusProperty(selectedId);else window.fitProperties();
   renderMarkers();
 }catch(e){post("error")}
};
function addMarker(lat,lon,label,kind,title,action){
 const chip=document.createElement("div");chip.className="marker "+kind;chip.textContent=label;
 const marker=new AdvancedMarkerElement({map,position:{lat,lng:lon},content:chip,title});
 marker.addListener("click",action);markers.push(marker);
}
let readyPosted=false;
function renderMarkers(){
 if(!map)return;
 for(const m of markers)m.map=null;markers=[];
 const z=map.getZoom()||12;
 if(z<14&&!selectedId){
   for(const g of groups)addMarker(g.lat,g.lon,String(g.items.length),"cluster",g.scheme+" — "+g.items.length+" listings",()=>{map.setCenter({lat:g.lat,lng:g.lon});map.setZoom(15);renderMarkers()});
 }else{
   const bounds=map.getBounds();
   for(const g of groups)for(const p of g.items){
     if(bounds&&p.id!==selectedId&&!bounds.contains({lat:p.lat,lng:p.lon}))continue;
     addMarker(p.lat,p.lon,p.price,p.id===selectedId?"selected":"",p.title+" — "+p.price,()=>{selectedId=p.id;renderMarkers();post("select:"+p.id)});
   }
 }

}
window.focusProperty=id=>{selectedId=id;for(const g of groups){const p=g.items.find(x=>x.id===id);if(p&&map){map.setCenter({lat:p.lat,lng:p.lon});map.setZoom(16);renderMarkers();return}}};
window.changeType=type=>map?.setMapTypeId(type);
window.changeZoom=delta=>{if(map)map.setZoom(Math.max(3,Math.min(21,(map.getZoom()||12)+delta)))};
window.fitProperties=()=>{if(!map)return;selectedId=0;if(groups.length){const bounds=new google.maps.LatLngBounds();for(const g of groups)bounds.extend({lat:g.lat,lng:g.lon});if(groups.length===1){map.setCenter(bounds.getCenter());map.setZoom(14)}else map.fitBounds(bounds,65)}else{map.setCenter({lat:31.46,lng:74.32});map.setZoom(12)}renderMarkers()};
</script></body></html>
""";
#endif
    }
}
