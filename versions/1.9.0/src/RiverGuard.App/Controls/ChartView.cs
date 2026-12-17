using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.IO;
using RiverGuard.Core;

namespace RiverGuard.Controls;

// Интерактивные научные графики
public class ChartLine
{
    public string Name { get; set; } = "";
    public Color Color { get; set; } = Colors.Turquoise;
    public List<Sample> Points { get; set; } = new();
    public bool Fill { get; set; }
    public bool Dashed { get; set; }
}
public sealed partial class ChartView : FrameworkElement
{
    public List<ChartLine> Lines { get; } = new();
    public string XTitle { get; set; } = "";
    public string YTitle { get; set; } = "";
    public string EmptyMessage { get; set; } = "Выполните расчёт, чтобы увидеть данные";
    public double? MarkerX { get; set; }
    public double TextScale {get;set;}=1;
    public bool UseUiTheme {get;set;}=true;
    public bool Paper {get;set;}
    public Dictionary<double,string> XCategories {get;}=new();
    public Dictionary<double,string> PointLabels {get;}=new();
    private List<double> xTicks=new(),yTicks=new();
    private double legendBottom;
    private Point? pointer;
    private double minX,maxX,minY,maxY;
    private Rect plot;
    public ChartView()
    {
        MinHeight=180;ClipToBounds=true;
        MouseMove+=(s,e)=>{pointer=e.GetPosition(this);InvalidateVisual();};
        MouseLeave+=(s,e)=>{pointer=null;InvalidateVisual();};
    }
    public void Refresh(){if(ActualWidth>100){double needed=Legend(ActualWidth).Select(v=>v.Y+v.Height+180).DefaultIfEmpty(180).Max();if(Math.Abs(MinHeight-needed)>1)MinHeight=needed;}InvalidateVisual();}
    private Brush Brush(string hex)
    {
        if(Paper)hex=hex switch{"#141E30"=>"#FFFFFF","#26344B"=>"#D2DCE7","#243B55"=>"#EEF3F8","#F0F8FF"=>"#203249",_=>"#354A60"};
        var color=(Color)ColorConverter.ConvertFromString(hex);string role=hex is "#141E30" or "#243B55"?"Bg":hex=="#26344B"?"Line":"Fg";
        return new SolidColorBrush(UseUiTheme?ThemeService.Transform(color,role):color);
    }
    private Color LineColor(Color color)=>Paper?Color.FromRgb((byte)(color.R*.65),(byte)(color.G*.65),(byte)(color.B*.65)):UseUiTheme?ThemeService.Transform(color):color;
    private void Text(DrawingContext dc,string text,double x,double y,double size=11,Brush? ink=null)
    { var value=new FormattedText(text,CultureInfo.CurrentCulture,FlowDirection.LeftToRight,new Typeface("Segoe UI"),size*TextScale,ink??Brush("#91A4BE"),VisualTreeHelper.GetDpi(this).PixelsPerDip){MaxTextWidth=Math.Max(20,ActualWidth-x-8)};dc.DrawText(value,new Point(x,y)); }
    private Point Map(Sample p)=>new(plot.Left+(p.X-minX)/(maxX-minX)*plot.Width,plot.Bottom-(p.Y-minY)/(maxY-minY)*plot.Height);
    public static double NiceStep(double span,int target=6)
    {
        if(!double.IsFinite(span)||span<=0)return 1;
        double raw=span/Math.Max(2,target),power=Math.Pow(10,Math.Floor(Math.Log10(raw))),fraction=raw/power;
        return (fraction<=1?1:fraction<=2?2:fraction<=5?5:10)*power;
    }
    public static string AxisNumber(double value)=>value==0?"0":Math.Abs(value)>=1e7||Math.Abs(value)<.001?value.ToString("G4",CultureInfo.CurrentCulture):value.ToString("0.###",CultureInfo.CurrentCulture);
    private IEnumerable<(ChartLine Line,double X,double Y,double Height)> Legend(double width)
    {
        double x=12,y=31*TextScale;
        foreach(var line in Lines){double natural=line.Name.Length*6*TextScale+36,length=Math.Min(width-20,natural),rows=Math.Max(1,Math.Ceiling(natural/Math.Max(20,width-24)));if(x+length>width-10){x=12;y+=22*TextScale;}yield return(line,x,y,rows*22*TextScale);if(rows>1){x=12;y+=rows*22*TextScale;}else x+=length;}
    }
    private bool Layout(double width,double height)
    {
        var data=Lines.SelectMany(l=>l.Points).Where(p=>double.IsFinite(p.X)&&double.IsFinite(p.Y)).ToArray();if(data.Length==0)return false;
        minX=data.Min(v=>v.X);maxX=data.Max(v=>v.X);minY=data.Min(v=>v.Y);maxY=data.Max(v=>v.Y);
        if(maxX==minX){minX-=.5;maxX+=.5;}if(maxY==minY){minY-=.5;maxY+=.5;}
        if(!double.IsFinite(maxX-minX)||!double.IsFinite(maxY-minY))return false;
        double xs=NiceStep(maxX-minX),ys=NiceStep(maxY-minY);minY=Math.Floor(minY/ys)*ys;maxY=Math.Ceiling(maxY/ys)*ys;
        if(maxY<=minY)maxY=minY+ys;
        xTicks=XCategories.Count>0?XCategories.Keys.OrderBy(v=>v).Where((v,i)=>i%Math.Max(1,(int)Math.Ceiling(XCategories.Count/7d))==0).ToList():Ticks(minX,maxX,xs);
        yTicks=Ticks(minY,maxY,ys);legendBottom=Legend(width).Select(v=>v.Y+v.Height+4).DefaultIfEmpty(36*TextScale).Max();
        double left=85*TextScale;plot=new Rect(left,legendBottom+8,Math.Max(20,width-left-24),Math.Max(20,height-legendBottom-95*TextScale));return true;
    }
    private static List<double> Ticks(double min,double max,double step)
    {
        var values=new List<double>();if(!double.IsFinite(step)||step<=0)return values;
        double first=Math.Ceiling(min/step)*step;for(int i=0;i<100&&first+i*step<=max+step*1e-8;i++)values.Add(first+i*step);return values;
    }
    public List<string> HoverValues(double x)=>Lines.Where(l=>l.Points.Any(p=>double.IsFinite(p.X)&&double.IsFinite(p.Y))).Select(l=>{var p=l.Points.Where(p=>double.IsFinite(p.X)&&double.IsFinite(p.Y)).MinBy(p=>Math.Abs(p.X-x))!;return l.Name+": "+p.Y.ToString("F3",CultureInfo.CurrentCulture)+" · "+(PointLabels.TryGetValue(p.X,out var name)||XCategories.TryGetValue(p.X,out name)?name:p.X.ToString("F3",CultureInfo.CurrentCulture));}).ToList();
    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);double w=ActualWidth,h=ActualHeight;dc.DrawRectangle(Brush("#141E30"),null,new Rect(0,0,w,h));if(w<100||h<100)return;
        if(!Layout(w,h)){Text(dc,EmptyMessage,20,h/2,12);return;}
        Text(dc,YTitle,12,4,11);Text(dc,XTitle,plot.Left,h-43*TextScale,10);
        foreach(var item in Legend(w)){dc.DrawEllipse(new SolidColorBrush(LineColor(item.Line.Color)),null,new(item.X+3,item.Y+8),3,3);Text(dc,item.Line.Name,item.X+12,item.Y,10);}
        foreach(double value in yTicks){double y=Map(new(minX,value)).Y;dc.DrawLine(new Pen(Brush("#26344B"),.7),new(plot.Left,y),new(plot.Right,y));Text(dc,AxisNumber(value),8,y-7*TextScale,10);}
        foreach(double value in xTicks){double x=Map(new(value,minY)).X;dc.DrawLine(new Pen(Brush("#26344B"),.7),new(x,plot.Top),new(x,plot.Bottom));Text(dc,XCategories.TryGetValue(value,out var name)?name:AxisNumber(value),Math.Clamp(x-16,0,Math.Max(0,w-95)),plot.Bottom+8,9);}
        dc.PushClip(new RectangleGeometry(plot));
        foreach(var line in Lines)
        {
            var valid=line.Points.Where(p=>double.IsFinite(p.X)&&double.IsFinite(p.Y)).ToArray();if(valid.Length==0)continue;var color=LineColor(line.Color);
            var geometry=new StreamGeometry();using(var ctx=geometry.Open()){ctx.BeginFigure(Map(valid[0]),false,false);ctx.PolyLineTo(valid.Skip(1).Select(Map).ToArray(),true,false);}
            dc.DrawGeometry(null,new Pen(new SolidColorBrush(color),2){DashStyle=line.Dashed?DashStyles.Dash:DashStyles.Solid},geometry);
            if(valid.Length<40)foreach(var p in valid)dc.DrawEllipse(new SolidColorBrush(color),null,Map(p),3,3);
        }
        if(MarkerX is double marker&&marker>=minX&&marker<=maxX){double x=Map(new(marker,minY)).X;dc.DrawLine(new Pen(Brush("#B5A2FF"),1){DashStyle=DashStyles.Dash},new(x,plot.Top),new(x,plot.Bottom));}dc.Pop();
        if(pointer is Point mouse&&plot.Contains(mouse))
        {
            double x=minX+(mouse.X-plot.Left)/plot.Width*(maxX-minX);var lines=HoverValues(x);double height=(lines.Count*18+12)*TextScale,width=Math.Min(w-20,430*TextScale);
            double tx=Math.Clamp(mouse.X+12,0,Math.Max(0,w-width)),ty=Math.Clamp(mouse.Y-height,0,Math.Max(0,h-height));dc.DrawRoundedRectangle(Brush("#243B55"),null,new Rect(tx,ty,width,height),5,5);
            for(int i=0;i<lines.Count;i++)Text(dc,lines[i],tx+8,ty+(6+i*18)*TextScale,10,Brush("#F0F8FF"));
        }
    }
    public byte[] Png(int width=1000,int height=400,double textScale=1)
    {
        var copy=new ChartView{XTitle=XTitle,YTitle=YTitle,EmptyMessage=EmptyMessage,Width=width,Height=height,MarkerX=MarkerX,TextScale=textScale,UseUiTheme=false,Paper=true};copy.Lines.AddRange(Lines);foreach(var item in XCategories)copy.XCategories.Add(item.Key,item.Value);
        height=Math.Max(height,(int)Math.Ceiling(copy.Legend(width).Select(v=>v.Y+v.Height+260*textScale).DefaultIfEmpty(height).Max()));copy.Height=height;
        copy.Measure(new(width,height));copy.Arrange(new Rect(0,0,width,height));copy.UpdateLayout();
        var bitmap=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);bitmap.Render(copy);
        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));using var ms=new MemoryStream();encoder.Save(ms);return ms.ToArray();
    }
}
