using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Text.Json;
#if WEBVIEW2_AVAILABLE
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
#endif

namespace HousingHub;

internal sealed partial class MainForm
{
    // Geographical references are neighborhood-scale only. The example listings have no surveyed addresses.
    private static readonly Dictionary<string,(double Lat,double Lon)> BuyerNeighborhoods = new(){
        ["DHA Phase 6"]=(31.4747,74.4565),["DHA Phase 8"]=(31.49091,74.44931),
        ["DHA Phase 5"]=(31.4576,74.39554),["Bahria Town"]=(31.38136,74.18635),
        ["Gulberg III"]=(31.49010,74.34193),["Johar Town"]=(31.46316,74.29392),
        ["Lake City"]=(31.35361,74.25268),["Park View City"]=(31.482,74.198),
        ["LDA Avenue I"]=(31.41525,74.20935),["Askari XI"]=(31.44116,74.43064),
        ["Valencia Town"]=(31.40667,74.25827),["DHA Phase 9 Town"]=(31.4378,74.439),
        ["DHA Phase 9 Prism"]=(31.418803,74.379029),["Bahria Orchard"]=(31.314918,74.215507),["Al Kabir Town"]=(31.351,74.247)
    };

    private sealed class GeographicMapPanel:UserControl
    {
        private BuyerProperty[] properties;
        private readonly Action<BuyerProperty> open;
        private readonly Action<BuyerProperty> real;
        private readonly OfflinePinMap reference;
        private readonly Label banner;
        private readonly Panel offlineCard;
        private BuyerProperty? focused;
        private bool live;
#if WEBVIEW2_AVAILABLE
        private WebView2? web;
        private bool mapReady;
        private bool started;
#endif
        public GeographicMapPanel(BuyerProperty[] list,Action<BuyerProperty> selection,Action<BuyerProperty> realMap)
        {
            properties=list;open=selection;real=realMap;Dock=DockStyle.Fill;Margin=Padding.Empty;BackColor=Color.White;
            var root=LuxuryTheme.Rows(32,0,34);root.Padding=new Padding(0);Controls.Add(root);
            banner=BuyerLabel("LAHORE  /  Street reference · checking live map",10,SearchInk,true);banner.Padding=new Padding(9,5,5,0);root.Controls.Add(banner,0,0);
            var canvas=new Panel{Dock=DockStyle.Fill,BackColor=Color.FromArgb(233,238,229),Margin=Padding.Empty};root.Controls.Add(canvas,0,1);
            reference=new OfflinePinMap(list,selection);canvas.Controls.Add(reference);
            offlineCard=new Panel{Width=310,Height=205,BackColor=Color.White,Visible=false,Padding=new Padding(13),Anchor=AnchorStyles.Bottom|AnchorStyles.Right};
            canvas.Controls.Add(offlineCard);
            canvas.Resize+=(_,_)=>offlineCard.Location=new Point(Math.Max(0,canvas.ClientSize.Width-offlineCard.Width-12),Math.Max(0,canvas.ClientSize.Height-offlineCard.Height-34));
            var attribution=BuyerLabel("Neighborhood-level locations · Not exact plot boundaries",9,SearchMuted);attribution.Padding=new Padding(8,5,2,0);root.Controls.Add(attribution,0,2);
#if WEBVIEW2_AVAILABLE
            Load+=async (_,_)=> {
                if(started||IsDisposed)return;started=true;
                try{
                    web=new WebView2{Dock=DockStyle.Fill,Margin=Padding.Empty};
                    canvas.Controls.Add(web);reference.Visible=true;reference.BringToFront();
                    var env=await CoreWebView2Environment.CreateAsync(userDataFolder:Path.Combine(AppContext.BaseDirectory,"MapWebViewCache"));
                    if(IsDisposed)return;
                    await web.EnsureCoreWebView2Async(env);
                    if(IsDisposed)return;
                    web.CoreWebView2.Settings.AreDefaultContextMenusEnabled=false;
                    web.CoreWebView2.Settings.AreDevToolsEnabled=false;
                    web.CoreWebView2.Settings.IsStatusBarEnabled=false;
                    web.CoreWebView2.Settings.UserAgent=web.CoreWebView2.Settings.UserAgent+" LahoreHousingHubPreview/1.0";
                    web.CoreWebView2.NavigationStarting+=(_,e)=>{if(e.Uri!="about:blank")e.Cancel=true;};
                    web.CoreWebView2.NewWindowRequested+=(_,e)=>e.Handled=true;
                    web.CoreWebView2.WebMessageReceived+=(_,e)=>{
                        if(IsDisposed)return;
                        string message;
                        try{message=e.TryGetWebMessageAsString();}catch{return;}
                        if(message=="ready"){mapReady=true;live=true;offlineCard.Visible=false;reference.Visible=false;banner.Text="Lahore  |  Interactive OpenStreetMap";web.Visible=true;web.BringToFront();if(focused!=null)FocusProperty(focused);}
                        else if(message=="offline"&&!live)ShowFallback();
                        else if(message=="copyright"){try{Process.Start(new ProcessStartInfo("https://www.openstreetmap.org/copyright"){UseShellExecute=true});}catch{}}
                        else if(message.StartsWith("select:")&&int.TryParse(message[7..],out int pick)){var p=properties.FirstOrDefault(p=>p.Id==pick);if(p is not null)open(p);}
                        else if(message.StartsWith("open:")&&int.TryParse(message[5..],out int id)){var p=properties.FirstOrDefault(p=>p.Id==id);if(p is not null)open(p);}
                        else if(message.StartsWith("map:")&&int.TryParse(message[4..],out int m)){var p=properties.FirstOrDefault(p=>p.Id==m);if(p is not null)real(p);}
                    };
                    web.CoreWebView2.DOMContentLoaded+=async (_,_)=>{if(!IsDisposed&&web is not null)await SetMapData();};
                    web.NavigateToString(MapHtml);
                    var timer=new System.Windows.Forms.Timer{Interval=12000};
                    timer.Tick+=(_,_)=>{timer.Stop();timer.Dispose();if(!IsDisposed&&!live)ShowFallback();};
                    Disposed+=(_,_)=>{timer.Stop();timer.Dispose();};timer.Start();
                }catch(Exception){if(!IsDisposed)ShowFallback();}
            };
#else
            ShowFallback();
#endif
        }
        private void ShowFallback()
        {
            live=false;
            banner.Text="Lahore  |  Offline street reference (live connection unavailable)";
            reference.Visible=true;
            reference.BringToFront();
#if WEBVIEW2_AVAILABLE
            if(web!=null)web.Visible=false;
#endif
            if(focused!=null)reference.FocusProperty(focused);
        }
        private string MapData()
        {
            var groups=properties.GroupBy(p=>p.Scheme).Where(g=>BuyerNeighborhoods.ContainsKey(g.Key)).Select(g=>{
                var c=BuyerNeighborhoods[g.Key];
                return new { scheme=g.Key,lat=c.Lat,lon=c.Lon,items=g.Select(p=>{var loc=DemoLocation(p);return new{ id=p.Id,title=p.Title,price=p.Price,type=p.Type,area=p.Area,lat=loc.Lat,lon=loc.Lon };}).ToArray() };
            });
            return JsonSerializer.Serialize(groups);
        }
#if WEBVIEW2_AVAILABLE
        private async Task SetMapData(){try{if(web?.CoreWebView2 is not null)await web.ExecuteScriptAsync("window.setListings && window.setListings("+MapData()+")");}catch{}}
#endif
        public void ChangeProperties(BuyerProperty[] p){properties=p;focused=null;offlineCard.Visible=false;
#if WEBVIEW2_AVAILABLE
            _=SetMapData();
#endif
        }
        public void FocusProperty(BuyerProperty p)
        {
            focused=p;reference.FocusProperty(p);
#if WEBVIEW2_AVAILABLE
            if(live&&mapReady){_ = web!.ExecuteScriptAsync("window.focusProperty("+p.Id+")");return;}
#endif
            banner.Text=p.Scheme+" / Offline street reference · approximate neighborhood location";
        }        private void ShowOfflineSelection(BuyerProperty p){
            BuyerClear(offlineCard);offlineCard.Visible=true;offlineCard.BringToFront();
            var panel=LuxuryTheme.Rows(35,26,34,40,40);panel.BackColor=Color.White;offlineCard.Controls.Add(panel);
            panel.Controls.Add(LightText(p.Scheme,15,true,true),0,0);
            panel.Controls.Add(LightText("Selected locality - live position unavailable",9,false,false,SearchMuted),0,1);
            panel.Controls.Add(LightText(p.Title+" | "+p.Price,10,true),0,2);
            panel.Controls.Add(new Button{Text="View property",Dock=DockStyle.Fill,FlatStyle=FlatStyle.Flat,BackColor=LuxuryTheme.Emerald,ForeColor=Color.White,Cursor=Cursors.Hand},0,3);panel.Controls[3].Click+=(_,_)=>open(p);
            var links=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false,Margin=Padding.Empty};var external=new Button{Text="Google Maps",Width=160,Height=32,FlatStyle=FlatStyle.Flat,BackColor=Color.White,ForeColor=SearchInk};external.Click+=(_,_)=>real(p);var close=new Button{Text="Back",Width=75,Height=32,FlatStyle=FlatStyle.Flat,BackColor=Color.White,ForeColor=SearchInk};close.Click+=(_,_)=>{focused=null;offlineCard.Visible=false;};links.Controls.Add(external);links.Controls.Add(close);panel.Controls.Add(links,0,4);
        }
        public void Zoom(float factor){
#if WEBVIEW2_AVAILABLE
            if(live){_=web!.ExecuteScriptAsync(factor>1?"window.changeZoom(1)":"window.changeZoom(-1)");return;}
#endif
            reference.Zoom(factor);
        }
        public void Reset(){
#if WEBVIEW2_AVAILABLE
            if(live){_=web!.ExecuteScriptAsync("window.resetView()");return;}
#endif
            focused=null;offlineCard.Visible=false;banner.Text="LAHORE  /  Offline vector map";reference.Reset();
        }
        private sealed class MapReference:Panel
        {
            private readonly Image? image=MarketAsset("lahore-map-reference");
            private float zoom=1;private PointF offset;private Point? start;
            public MapReference(){
                Dock=DockStyle.Fill;BackColor=Color.FromArgb(237,240,232);DoubleBuffered=true;Cursor=Cursors.SizeAll;Margin=Padding.Empty;
                AccessibleName="Lahore historical geographic reference map. Use real map button for current neighborhood detail.";
                MouseDown+=(_,e)=>start=e.Location;MouseMove+=(_,e)=>{if(start is Point pt&&e.Button==MouseButtons.Left){offset.X+=e.X-pt.X;offset.Y+=e.Y-pt.Y;start=e.Location;Invalidate();}};
                MouseUp+=(_,_)=>start=null;MouseWheel+=(_,e)=>ZoomBy(e.Delta>0?1.18f:.85f);Disposed+=(_,_)=>image?.Dispose();
            }
            public void ZoomBy(float value){zoom=Math.Clamp(zoom*value,1,4);Invalidate();}
            public void ResetView(){zoom=1;offset=PointF.Empty;Invalidate();}
            protected override void OnPaint(PaintEventArgs e){
                base.OnPaint(e);if(image is not null){
                    float scale=Math.Min(Width/(float)image.Width,Height/(float)image.Height)*zoom;
                    float w=image.Width*scale,h=image.Height*scale;e.Graphics.InterpolationMode=InterpolationMode.HighQualityBicubic;
                    e.Graphics.DrawImage(image,(Width-w)/2+offset.X,(Height-h)/2+offset.Y,w,h);
                }
                using var f=new Font("Segoe UI",9,FontStyle.Bold);using var b=new SolidBrush(Color.FromArgb(245,249,246,236));using var dark=new SolidBrush(LuxuryTheme.Forest);
                string msg="Geographic reference • Nomi887 / Wikimedia Commons • CC BY-SA 3.0";
                var size=e.Graphics.MeasureString(msg,f);e.Graphics.FillRectangle(b,0,Math.Max(0,Height-23),Width,23);e.Graphics.DrawString(msg,f,dark,6,Math.Max(0,Height-20));
            }
        }
#if WEBVIEW2_AVAILABLE
        private const string MapHtml="""
<!doctype html>
<html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<style>
*{box-sizing:border-box}html,body{margin:0;height:100%;font-family:Segoe UI,Arial,sans-serif;overflow:hidden;background:#e7ebdf}#map{position:absolute;inset:0;overflow:hidden;touch-action:none;cursor:grab}#map.drag{cursor:grabbing}#layers{position:absolute;inset:0;pointer-events:none}.tile{position:absolute;width:256px;height:256px;user-select:none;pointer-events:none}#markers{position:absolute;inset:0;pointer-events:none}.marker{position:absolute;transform:translate(-50%,-50%);border:1px solid #f1e1a8;border-radius:20px;background:#14392d;color:white;box-shadow:0 3px 9px #19332966;padding:7px 11px;cursor:pointer;font-size:12px;font-weight:600;pointer-events:auto;white-space:nowrap}.marker:hover,.marker.active{background:#087a5b;z-index:10}.marker small{font-size:10px;font-weight:500;color:#e9dcaf}.tools{position:absolute;top:12px;left:12px;display:grid;gap:6px;z-index:30}.tools button{width:38px;height:38px;border-radius:8px;border:1px solid #ddd;background:#fff;color:#173d32;font-size:22px;cursor:pointer;box-shadow:0 2px 8px #23352b22}.tools button:last-child{font-size:12px;font-weight:600}#notice{position:absolute;right:12px;top:12px;background:#fff;padding:9px 12px;border-radius:10px;font-size:11px;color:#2d4139;box-shadow:0 2px 8px #23352b20;pointer-events:none}#legend{position:absolute;bottom:12px;left:12px;background:#fff;border-radius:8px;padding:7px 9px;font-size:11px;color:#294139;box-shadow:0 2px 8px #23352b22}.dot{display:inline-block;width:10px;height:10px;background:#087a5b;border-radius:100%;margin-right:5px}#attribution{position:absolute;bottom:0;right:0;background:#ffffffe8;font-size:10px;padding:3px 6px;z-index:50}#attribution a{color:#185c42;cursor:pointer;text-decoration:underline}#popup{position:absolute;bottom:42px;right:10px;background:#fff;border-radius:12px;width:255px;max-width:calc(100% - 60px);padding:13px;box-shadow:0 5px 24px #162d2a55;display:none;max-height:55%;overflow:auto;z-index:40;color:#163a2e}#popup h3{margin:0 20px 5px 0;font-size:15px}#popup .sub{font-size:11px;color:#69756e;margin-bottom:9px}.listing{border-top:1px solid #e7ebe8;padding:8px 0;display:grid;gap:4px;font-size:12px}.listing button{border:0;background:#087a5b;color:white;padding:6px 8px;border-radius:6px;cursor:pointer;font-weight:600}.listing .loc{background:#e8eeea;color:#163a2e}.price{font-weight:700;color:#087a5b}#close{position:absolute;top:9px;right:9px;border:0;background:#f3f3f0;font-size:19px;cursor:pointer;border-radius:30px}
</style></head><body><div id="map"><div id="layers"></div><div id="markers"></div></div>
<div class="tools"><button onclick="changeZoom(1)" title="Zoom in">+</button><button onclick="changeZoom(-1)" title="Zoom out">−</button><button onclick="resetView()" title="Reset view">Fit</button></div>
<div id="notice">LAHORE · NEIGHBORHOOD VIEW</div><div id="legend"><span class="dot"></span>Listings grouped by locality</div>
<div id="attribution">© <a onclick="post('copyright')">OpenStreetMap contributors</a></div>
<div id="popup"></div>
<script>
let lat=31.42,lon=74.32,z=11,groups=[],ready=false,down=null,redrawTimer=null,renderToken=0,initial=true;
const map=document.getElementById('map'),layers=document.getElementById('layers'),marks=document.getElementById('markers'),popup=document.getElementById('popup');
function post(m){if(window.chrome&&chrome.webview)chrome.webview.postMessage(m)}
function project(a,b){let s=256*Math.pow(2,z),r=a*Math.PI/180;return [(b+180)/360*s,(1-Math.log(Math.tan(r)+1/Math.cos(r))/Math.PI)/2*s]}
function inverse(x,y){let s=256*Math.pow(2,z);return [Math.atan(Math.sinh(Math.PI*(1-2*y/s)))*180/Math.PI,x/s*360-180]}
function render(){
 let seq=++renderToken,w=map.clientWidth,h=map.clientHeight,c=project(lat,lon),left=c[0]-w/2,top=c[1]-h/2,max=Math.pow(2,z),present=new Set();
 if(w<1||h<1)return;
 for(let x=Math.floor(left/256);x<=Math.floor((left+w-1)/256);x++)for(let y=Math.floor(top/256);y<=Math.floor((top+h-1)/256);y++){
   if(y<0||y>=max)continue;let k=z+'-'+x+'-'+y;present.add(k);
   let tile=document.getElementById('t'+k);if(!tile){tile=document.createElement('img');tile.id='t'+k;tile.className='tile';tile.draggable=false;tile.alt='';tile.onload=()=>{if(!ready){ready=true;post('ready')}};tile.onerror=()=>{};tile.src='https://tile.openstreetmap.org/'+z+'/'+((x%max+max)%max)+'/'+y+'.png';layers.append(tile)}
   tile.style.left=(x*256-left)+'px';tile.style.top=(y*256-top)+'px';
 }
 for(let t of [...layers.children])if(!present.has(t.id.slice(1)))t.remove();
 marks.replaceChildren();
 for(let g of (z>=14?groups.flatMap(a=>a.items.map(i=>({scheme:a.scheme,lat:i.lat,lon:i.lon,items:[i]}))):groups)){let v=project(g.lat,g.lon),x=v[0]-left,y=v[1]-top;if(x<-90||x>w+90||y<-40||y>h+40)continue;
  let b=document.createElement('button');b.className='marker';b.style.left=x+'px';b.style.top=y+'px';b.title=g.scheme+' • '+g.items.length+' demo listings';b.textContent=g.scheme+' · '+g.items.length;
  if(z>=14){b.textContent=g.items[0].price;b.onclick=e=>{e.stopPropagation();post("select:"+g.items[0].id)}}else b.onclick=e=>{e.stopPropagation();showGroup(g)};marks.append(b)}
 if(initial){initial=false;setTimeout(()=>{if(!ready)post('offline')},8500)}
}
function showGroup(g){
 popup.replaceChildren();popup.style.display='block';let close=document.createElement('button');close.id='close';close.textContent='×';close.onclick=()=>popup.style.display='none';popup.append(close);
 let h=document.createElement('h3');h.textContent=g.scheme;popup.append(h);let sub=document.createElement('div');sub.className='sub';sub.textContent='Neighborhood-level reference · '+g.items.length+' sample listings';popup.append(sub);
 for(let item of g.items){let row=document.createElement('div');row.className='listing';let title=document.createElement('strong');title.textContent=item.title;let price=document.createElement('span');price.className='price';price.textContent=item.price+' · '+item.area;let action=document.createElement('button');action.textContent='Locate listing';action.onclick=()=>post('select:'+item.id);let loc=document.createElement('button');loc.className='loc';loc.textContent='Open neighborhood map';loc.onclick=()=>post('map:'+item.id);row.append(title,price,action,loc);popup.append(row)}
}
window.setListings=function(items){groups=items;render()};
window.focusProperty=function(id){for(let g of groups){let item=g.items.find(i=>i.id===id);if(item){lat=item.lat;lon=item.lon;z=15;render();showGroup({scheme:g.scheme,items:[item]});return;}}};
window.focusArea=function(name){let g=groups.find(x=>x.scheme===name);if(!g)return;lat=g.lat;lon=g.lon;z=14;render();showGroup(g)};
window.changeZoom=function(delta){z=Math.max(10,Math.min(17,z+delta));popup.style.display='none';render()};
window.resetView=function(){lat=31.42;lon=74.32;z=11;popup.style.display='none';render()};
map.addEventListener('pointerdown',e=>{if(e.target.closest('button'))return;down={x:e.clientX,y:e.clientY,c:project(lat,lon)};map.setPointerCapture(e.pointerId);map.classList.add('drag');popup.style.display='none'});
map.addEventListener('pointermove',e=>{if(!down)return;let dx=e.clientX-down.x,dy=e.clientY-down.y;layers.style.transform=marks.style.transform='translate('+dx+'px,'+dy+'px)'});
map.addEventListener('pointerup',e=>{if(!down)return;let c=inverse(down.c[0]+down.x-e.clientX,down.c[1]+down.y-e.clientY);lat=Math.max(-85,Math.min(85,c[0]));lon=c[1];down=null;map.classList.remove('drag');layers.style.transform=marks.style.transform='';render()});
map.addEventListener('pointercancel',()=>{down=null;map.classList.remove('drag');layers.style.transform=marks.style.transform=''});
map.addEventListener('wheel',e=>{e.preventDefault();clearTimeout(redrawTimer);redrawTimer=setTimeout(()=>changeZoom(e.deltaY<0?1:-1),80)},{passive:false});
window.addEventListener('resize',()=>{clearTimeout(redrawTimer);redrawTimer=setTimeout(render,100)});render();
</script></body></html>
""";
#endif
    }
}
