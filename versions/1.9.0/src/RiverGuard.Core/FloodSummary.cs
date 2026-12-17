using System.Globalization;
namespace RiverGuard.Core;
public sealed record EvacuationInterval(string Zone,double FromKm,double ToKm);
public sealed record BankAreas(double Left,double Right){public double Total=>Left+Right;}
public static class FloodSummary
{
    public static double AlgebraicDangerDepth(ZoneCriteria criteria,SectionResult row)=>criteria.UseDepthAndVelocity?Math.Max(criteria.AlternativeDepth,criteria.AlternativeVelocity==0?0:row.MaxVelocity>0?criteria.AlternativeVelocity*row.MaxDepth/row.MaxVelocity:double.PositiveInfinity):criteria.DangerDepth;
    public static (double Left,double Right) Extent(SimulationResult r,SectionResult row,int zone)
    {
        if(r.VolnaComparison?.NoAccident==true)return (0,0);
        if(zone==2&&!ZoneEvaluation.DestructionReached(r.Source.Zones,row.ArrivalHours))return (0,0);
        var input=r.Source.Sections.Single(s=>s.Name==row.Name);
        if(zone==1&&r.Source.Zones.UseDepthAndVelocity&&!r.HasMassBalance)return new SectionGeometry(input,Math.Max(40,row.MaxDepth+10)).Extent(row.MaxLevel-AlgebraicDangerDepth(r.Source.Zones,row));
        if(zone==1&&r.Source.Zones.UseDepthAndVelocity&&r.HasMassBalance)
        {
            var geometry=new SectionGeometry(input,Math.Max(40,row.MaxDepth+10));var full=geometry.Extent(row.MaxLevel);double conveyance=0;
            for(int i=0;i<200;i++){double x=-full.Left+(full.Left+full.Right)*(i+.5)/200;conveyance+=Math.Pow(Math.Max(0,row.MaxLevel-geometry.BedAt(x)),5d/3)*(full.Left+full.Right)/200;}
            return geometry.Extent(row.MaxLevel-ZoneEvaluation.EffectiveDangerDepth(r.Source.Zones,row.DischargeAtPeak,conveyance));
        }
        double depth=zone==0?r.Source.Zones.FloodDepth:zone==1?r.Source.Zones.DangerDepth:r.Source.Zones.DestructionDepth;
        return new SectionGeometry(input,Math.Max(40,row.MaxDepth+10)).Extent(row.MaxLevel-depth);
    }
    public static BankAreas Areas(SimulationResult r,int zone)
    {
        double left=0,right=0;var rows=r.Sections.OrderBy(s=>s.Distance).ToArray();
        for(int i=1;i<rows.Length;i++){var a=Extent(r,rows[i-1],zone);var b=Extent(r,rows[i],zone);double dx=(rows[i].Distance-rows[i-1].Distance)/2;left+=dx*(a.Left+b.Left);right+=dx*(a.Right+b.Right);}
        return new(left/1e6,right/1e6);
    }
    public static List<EvacuationInterval> Evacuation(SimulationResult r)
    {
        var rows=r.Sections.OrderBy(s=>s.Distance).ToArray();var intervals=new List<EvacuationInterval>();
        void Add(string category,double from,double to){if(intervals.Count>0&&intervals[^1].Zone==category&&Math.Abs(intervals[^1].ToKm-from)<1e-9)intervals[^1]=intervals[^1] with{ToKm=to};else intervals.Add(new(category,from,to));}
        for(int i=1;i<rows.Length;i++)
        {
            var a=rows[i-1];var b=rows[i];if(a.ArrivalHours==null||b.ArrivalHours==null){Add("не определено",a.Distance/1000,b.Distance/1000);continue;}
            double ta=a.ArrivalHours.Value,tb=b.ArrivalHours.Value;var cuts=new List<double>{0,1};
            if(ta!=tb)foreach(double boundary in new[]{r.Source.EvacuationHours,4d}){double f=(boundary-ta)/(tb-ta);if(f>0&&f<1)cuts.Add(f);}
            cuts.Sort();for(int j=1;j<cuts.Count;j++){double time=ta+(tb-ta)*(cuts[j]+cuts[j-1])/2;Add(time<=r.Source.EvacuationHours?"I":time<=4?"II":"III",(a.Distance+(b.Distance-a.Distance)*cuts[j-1])/1000,(a.Distance+(b.Distance-a.Distance)*cuts[j])/1000);}
        }
        return intervals;
    }
    public static string Narrative(SimulationResult r)
    {
        string F(double v)=>v.ToString("F3",CultureInfo.GetCultureInfo("ru-RU"));
        if(r.Sections.Count<2)return "По одному створу площадь и протяжённость зон не определяются. Поперечные параметры приведены в сводной таблице.";
        var lines=new List<string>();foreach(var (zone,name) in new[]{(0,"ВЗМ"),(1,"ВКЗМ"),(2,"КР")}){var area=Areas(r,zone);lines.Add($"{name}: {F(area.Total)} км², в том числе левый берег {F(area.Left)} км², правый {F(area.Right)} км².");}
        lines.Add("Полные геометрические зоны включают русло; площадь рассчитана только между заданными створами, без экстраполяции к плотине. Это схема, не ГИС-карта и не нормативное заключение.");
        lines.Add("Зоны эвакуации (интерполяция фронта): "+string.Join("; ",Evacuation(r).Select(v=>$"{v.Zone}: {F(v.FromKm)}–{F(v.ToKm)} км"))+".");return string.Join("\n",lines);
    }
}
