using System.Drawing.Drawing2D;

namespace HousingHub;

internal sealed partial class MainForm
{
    // The offline reference is reconstructed from the existing licensed geographic
    // map artwork, not from invented street geometry. Native paths stay sharp when
    // zoomed; the reference contains only the detail present in the source maps.
    private sealed class OfflineMapGeometry
    {
        private sealed record Layer(GraphicsPath Path,Color Color,Color? Outline);
        private readonly Layer[] layers;
        public int Width { get; }
        public int Height { get; }
        private OfflineMapGeometry(Layer[] layers,int width,int height){this.layers=layers;Width=width;Height=height;}
        private static readonly Color[] Colors={
            Color.FromArgb(205,227,240), // water
            Color.FromArgb(216,237,211), // vegetation
            Color.FromArgb(226,223,231), // airport / facilities
            Color.FromArgb(252,252,248), // local roads
            Color.FromArgb(249,216,139)  // arterial roads
        };
        private static int Classify(Color c,bool detailed)
        {
            int r=c.R,g=c.G,b=c.B;
            if(b-r>22 && b>=g-2 && g>140 && r<223)return 1;
            if(g-r>13 && g-b>6 && g>145 && r<235)return 2;
            if(r>188 && b-g>5 && r-g>5 && b>r-18 && g<241)return 3;
            if(r-g>15 && g-b>21 && r>150 && g>95 && b<206)return 5;
            if(detailed){
                if(r<239 && g<236 && b<234 && r>=g-10 && r-g<28 && g-b<37 && b>100)return 4;
            }else{
                if(r<239 && g<235 && b<226 && r>=g-13 && r-g<28 && g-b<49 && b>102)return 4;
            }
            return 0;
        }
        public static OfflineMapGeometry Load(string name,bool detailed)
        {
            using var source=MarketAsset(name);
            if(source==null)return new OfflineMapGeometry(Array.Empty<Layer>(),1,1);
            using var bmp=new Bitmap(source);
            int w=bmp.Width,h=bmp.Height;var classes=new byte[w*h];
            for(int y=0;y<h;y++)for(int x=0;x<w;x++)classes[y*w+x]=(byte)Classify(bmp.GetPixel(x,y),detailed);
            var output=new List<Layer>();
            for(byte category=1;category<=5;category++){
                var path=Trace(classes,w,h,category,detailed?1f:1.4f);
                var fill=category==4&&!detailed?Color.FromArgb(221,222,213):Colors[category-1]; Color? outline=category==4&&detailed?Color.FromArgb(189,192,178):category==5?Color.FromArgb(214,172,91):null;output.Add(new Layer(path,fill,outline));
            }
            return new OfflineMapGeometry(output.ToArray(),w,h);
        }
        private static GraphicsPath Trace(byte[] pixels,int w,int h,byte category,float minArea)
        {
            int stride=w+1;var edges=new byte[stride*(h+1)];
            // Each boundary follows clockwise-oriented pixel edges; holes retain
            // their opposite orientation. Coordinates are simplified into paths.
            for(int y=0;y<h;y++)for(int x=0;x<w;x++){
                int i=y*w+x;if(pixels[i]!=category)continue;
                int v=y*stride+x;
                if(y==0||pixels[i-w]!=category)edges[v]|=1;
                if(x==w-1||pixels[i+1]!=category)edges[v+1]|=2;
                if(y==h-1||pixels[i+w]!=category)edges[v+stride+1]|=4;
                if(x==0||pixels[i-1]!=category)edges[v+stride]|=8;
            }
            int[] move={1,stride,-1,-stride};var result=new GraphicsPath(FillMode.Alternate);
            for(int start=0;start<edges.Length;start++)while(edges[start]!=0){
                int dir=0;while((edges[start]&(1<<dir))==0)dir++;
                int vertex=start;var points=new List<PointF>();
                int steps=0;bool closed=false;
                do{
                    points.Add(new PointF(vertex%stride,vertex/stride));
                    edges[vertex]=(byte)(edges[vertex]&~(1<<dir));
                    vertex+=move[dir];if(vertex==start){closed=true;break;}
                    if(vertex<0||vertex>=edges.Length||edges[vertex]==0)break;
                    int r=(dir+1)&3,l=(dir+3)&3,b=(dir+2)&3;
                    dir=(edges[vertex]&(1<<r))!=0?r:(edges[vertex]&(1<<dir))!=0?dir:(edges[vertex]&(1<<l))!=0?l:b;
                }while(++steps<edges.Length*2);
                if(!closed||points.Count<4)continue;
                double area=0;for(int i=0;i<points.Count;i++){var p=points[i];var q=points[(i+1)%points.Count];area+=p.X*q.Y-q.X*p.Y;}
                if(Math.Abs(area)*.5<minArea)continue;
                points.Add(points[0]);var simple=Simplify(points,1.05f);
                if(simple.Length>=4)result.AddPolygon(simple[..^1]);
            }
            return result;
        }
        private static PointF[] Simplify(List<PointF> points,float tolerance)
        {
            var keep=new bool[points.Count];keep[0]=keep[^1]=true;
            var spans=new Stack<(int,int)>();spans.Push((0,points.Count-1));
            while(spans.Count>0){
                var(a,b)=spans.Pop();if(b-a<2)continue;
                PointF p=points[a],q=points[b];float dx=q.X-p.X,dy=q.Y-p.Y,den=dx*dx+dy*dy,best=tolerance*tolerance;int at=-1;
                for(int i=a+1;i<b;i++){float px=points[i].X-p.X,py=points[i].Y-p.Y;float t=den==0?0:Math.Clamp((px*dx+py*dy)/den,0,1);float ex=px-t*dx,ey=py-t*dy;float d=ex*ex+ey*ey;if(d>best){best=d;at=i;}}
                if(at>=0){keep[at]=true;spans.Push((a,at));spans.Push((at,b));}
            }
            return points.Where((_,i)=>keep[i]).ToArray();
        }
        public void Draw(Graphics g,RectangleF destination)
        {
            if(destination.Width<=0||destination.Height<=0)return;
            var state=g.Save();
            g.TranslateTransform(destination.Left,destination.Top);
            g.ScaleTransform(destination.Width/Width,destination.Height/Height);
            foreach(var layer in layers){if(layer.Outline is Color edge){using var pen=new Pen(edge,.65f){LineJoin=LineJoin.Round};g.DrawPath(pen,layer.Path);}using var brush=new SolidBrush(layer.Color);g.FillPath(brush,layer.Path);}
            g.Restore(state);
        }
    }
    private static readonly Lazy<OfflineMapGeometry> DetailedMapGeometry=new(()=>OfflineMapGeometry.Load("lahore-geographic",true));
    private static readonly Lazy<OfflineMapGeometry> RegionalMapGeometry=new(()=>OfflineMapGeometry.Load("lahore-street-context",false));
}
