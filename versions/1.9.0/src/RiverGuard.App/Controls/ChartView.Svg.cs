using System.Globalization;
using System.Text;
using System.Xml.Linq;
using RiverGuard.Core;

namespace RiverGuard.Controls;
public sealed partial class ChartView
{
    public byte[] Svg(int width=1200,int height=600)
    {
        var chart=new ChartView{XTitle=XTitle,YTitle=YTitle,TextScale=1.4,Paper=true,UseUiTheme=false};chart.Lines.AddRange(Lines);foreach(var pair in XCategories)chart.XCategories.Add(pair.Key,pair.Value);
        height=Math.Max(height,(int)Math.Ceiling(chart.Legend(width).Select(v=>v.Y+v.Height+360).DefaultIfEmpty(height).Max()));
        XNamespace ns="http://www.w3.org/2000/svg";string F(double n)=>n.ToString("0.###",CultureInfo.InvariantCulture);
        var root=new XElement(ns+"svg",new XAttribute("viewBox",$"0 0 {width} {height}"),new XAttribute("width",width),new XAttribute("height",height));
        root.Add(new XElement(ns+"rect",new XAttribute("width",width),new XAttribute("height",height),new XAttribute("fill","white")));
        void Text(string text,double x,double y,int size=15)
        {
            var element=new XElement(ns+"text",new XAttribute("x",F(x)),new XAttribute("y",F(y)),new XAttribute("font-family","Segoe UI, sans-serif"),new XAttribute("font-size",size),new XAttribute("fill","#25364B"));int limit=Math.Max(10,(int)((width-x-10)/(size*.55))),offset=0;
            while(offset<text.Length){int count=Math.Min(limit,text.Length-offset);if(offset+count<text.Length){int split=text.LastIndexOf(' ',offset+count-1,count);if(split>offset)count=split-offset+1;}element.Add(new XElement(ns+"tspan",new XAttribute("x",F(x)),new XAttribute("dy",offset==0?"0":"1.2em"),text.Substring(offset,count)));offset+=count;}root.Add(element);
        }
        Text(YTitle,12,20);
        if(!chart.Layout(width,height)){Text(EmptyMessage,20,height/2);return Encoding.UTF8.GetBytes(root.ToString());}
        foreach(var item in chart.Legend(width)){var c=chart.LineColor(item.Line.Color);string color=$"#{c.R:X2}{c.G:X2}{c.B:X2}";root.Add(new XElement(ns+"circle",new XAttribute("cx",F(item.X+3)),new XAttribute("cy",F(item.Y+8)),new XAttribute("r",3),new XAttribute("fill",color)));Text(item.Line.Name,item.X+12,item.Y+14);}
        foreach(double y in chart.yTicks){double py=chart.Map(new(chart.minX,y)).Y;root.Add(new XElement(ns+"line",new XAttribute("x1",F(chart.plot.Left)),new XAttribute("x2",F(chart.plot.Right)),new XAttribute("y1",F(py)),new XAttribute("y2",F(py)),new XAttribute("stroke","#D2DCE7")));Text(AxisNumber(y),8,py+5);}
        foreach(double x in chart.xTicks){double px=chart.Map(new(x,chart.minY)).X;Text(chart.XCategories.TryGetValue(x,out var label)?label:AxisNumber(x),Math.Clamp(px-16,0,width-100),chart.plot.Bottom+24,13);}
        foreach(var line in Lines)
        {
            var points=line.Points.Where(p=>double.IsFinite(p.X)&&double.IsFinite(p.Y)).Select(chart.Map).ToArray();if(points.Length==0)continue;
            var c=chart.LineColor(line.Color);string color=$"#{c.R:X2}{c.G:X2}{c.B:X2}";var shape=new XElement(ns+"polyline",new XAttribute("points",string.Join(" ",points.Select(p=>F(p.X)+","+F(p.Y)))),new XAttribute("fill","none"),new XAttribute("stroke",color),new XAttribute("stroke-width",2));if(line.Dashed)shape.Add(new XAttribute("stroke-dasharray","6 4"));root.Add(shape);if(points.Length<40)foreach(var point in points)root.Add(new XElement(ns+"circle",new XAttribute("cx",F(point.X)),new XAttribute("cy",F(point.Y)),new XAttribute("r",3),new XAttribute("fill",color)));
        }
        Text(XTitle,chart.plot.Left,height-10);return Encoding.UTF8.GetBytes(new XDocument(root).ToString());
    }
}
