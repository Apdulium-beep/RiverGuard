using System.Text.Json;
using RiverGuard.Core;
internal static class CompletionChecks
{
    public static void Run(Action<bool,string> check)
    {
        bool Near(double a,double b)=>Math.Abs(a-b)<1e-8*Math.Max(1,Math.Abs(b));
        var p=VolnaComparisonExamples.Oreshko();p.Isodates.LeftDepthStep=.5;p.Isodates.RightDepthStep=.7;p.Isodates.LeftVelocityStep=.4;p.Isodates.RightVelocityStep=.9;p.Isodates.TimeStepHours=2.1;
        string before=JsonSerializer.Serialize(p,ProjectData.Json);var solver=new Solver();var result=solver.Run(p);
        check(before==JsonSerializer.Serialize(p,ProjectData.Json),"completion contour postprocessing never modifies project input");
        check(result.Isolines.Count>0&&result.DryingContours.Count>0,"completion algebraic depth velocity and temporal contours available");
        foreach(var row in result.Sections)
        {
            var input=p.Sections.Single(s=>s.Name==row.Name);var contour=result.Isolines.Where(v=>v.Section==row.Name).ToArray();
            check(contour.All(v=>Near(v.Velocity,row.MaxVelocity*v.Depth/row.MaxDepth)),"completion transverse V equals Vmax h over Hmax "+row.Name);
            check(contour.Where(v=>v.Depth==0).All(v=>v.Velocity==0),"completion zero depth and zero velocity share endpoint "+row.Name);
            foreach(var (bank,step) in new[]{("Левый",.5),("Правый",.7)})
            {
                var depth=contour.Where(v=>v.Bank==bank&&v.Kind=="Глубина").ToArray();check(depth[0].Depth==row.MaxDepth&&depth[^1].Depth==0&&depth.Skip(1).SkipLast(1).All(v=>Near(v.Depth/step,Math.Round(v.Depth/step))),"completion independent bank depth step and maximum endpoint "+row.Name+bank);
            }
            var drying=result.DryingContours.Where(v=>v.Section==row.Name).ToArray();
            check(drying.All(v=>Near(v.ActualHours,v.CalculatedHours))&&drying.Where(v=>!v.IsBoundary).All(v=>Near(v.CalculatedHours/2.1,Math.Round(v.CalculatedHours/2.1))),"completion drying time grid and default actual duration "+row.Name);
            check(Near(drying.Where(v=>v.Bank=="Левый").Last().Distance,input.LeftWidth)&&Near(drying.Where(v=>v.Bank=="Правый").Last().Distance,input.RightWidth),"completion exact domestic-bank endpoint replaces unknown residual rule explicitly "+row.Name);
            check(Near(row.DryingRate!.Value,row.WaveHeight/(row.RecessionHours!.Value-row.PeakHours)),"completion supplied drying gradient formula "+row.Name);
        }
        var changed=p.CopyInputs();changed.Sections[0].ActualDryingHours=50;var actual=solver.Run(changed);var last=actual.DryingContours.Where(v=>v.Section==changed.Sections[0].Name).Last();
        check(Near(last.ActualHours,50)&&result.Sections.Zip(actual.Sections).All(v=>v.First.MaxDepth==v.Second.MaxDepth&&v.First.MaxDischarge==v.Second.MaxDischarge&&v.First.PeakHours==v.Second.PeakHours),"completion editable actual duration changes timing only not hydraulic solution");
        foreach(var change in new Action<ProjectData>[] {x=>x.Isodates.LeftDepthStep=0,x=>x.Isodates.TimeStepHours=double.NaN,x=>x.Sections[0].ActualDryingHours=-1,x=>x.Isodates=null!}){var invalid=p.CopyInputs();change(invalid);check(Validation.Errors(invalid).Count>0,"completion invalid contour settings rejected without hanging loops");}
        var closed=p.CopyInputs();closed.VolnaComparison.WidthFraction=0;var empty=solver.Run(closed);check(empty.Isolines.Count==0&&empty.DryingContours.Count==0,"completion closed breach does not fabricate inundation contours");
        var round=p.Copy();check(round.SchemaVersion==1&&round.Isodates.RightDepthStep==.7&&round.Isodates.TimeStepHours==2.1,"completion contour settings preserve schema-one round trip");
        var synthetic=new SimulationResult{Source=Examples.ThreeSections()};double[] distance={1000,3000,7000},time={0,2,6};for(int i=0;i<3;i++)synthetic.Sections.Add(new(){Name="Створ "+(i+1),Distance=distance[i],ArrivalHours=time[i]});
        var zones=FloodSummary.Evacuation(synthetic);check(zones.Count==3&&zones[0].Zone=="I"&&Near(zones[0].ToKm,2.5)&&zones[1].Zone=="II"&&Near(zones[1].ToKm,5)&&zones[2].Zone=="III","completion evacuation boundaries interpolated at 1.5 and 4 hours in kilometres");
        synthetic.Sections[1].ArrivalHours=6;synthetic.Sections[2].ArrivalHours=2;zones=FloodSummary.Evacuation(synthetic);check(Near(zones.Sum(v=>v.ToKm-v.FromKm),6)&&zones.All(v=>v.ToKm>=v.FromKm),"completion nonmonotone arrival time produces intervals without losing river length");
        synthetic.Sections[1].ArrivalHours=null;check(FloodSummary.Evacuation(synthetic).All(v=>v.Zone=="не определено"),"completion absent front never becomes a fictitious evacuation time");
        var areas=FloodSummary.Areas(result,0);check(areas.Left>0&&areas.Right>0&&Near(areas.Total,areas.Left+areas.Right),"completion complete flooded area split by bank in square kilometres");
        var optional=p.CopyInputs();optional.Zones.UseDepthAndVelocity=true;optional.Zones.AlternativeDepth=1;optional.Zones.AlternativeVelocity=.7;var alternate=solver.Run(optional);
        check(!p.Zones.UseDepthAndVelocity&&alternate.Sections.Zip(result.Sections).All(v=>v.First.MaxDepth==v.Second.MaxDepth&&v.First.MaxDischarge==v.Second.MaxDischarge),"completion optional depth AND velocity zone never modifies hydraulics and remains off by default");
        check(alternate.Sections.All(row=>Near(FloodSummary.AlgebraicDangerDepth(optional.Zones,row),Math.Max(1,.7*row.MaxDepth/row.MaxVelocity))),"completion optional algebraic danger boundary uses both supplied thresholds");
        check(FloodSummary.Narrative(result).Contains("км²")&&FloodSummary.Narrative(result).Contains("левый берег"),"completion textual result carries units and bank split");
    }
}
