using System.Text.Json;
using System.Text.Json.Nodes;
using RiverGuard.Core;

internal static class VolnaComparisonChecks
{
    public static void Run(Action<bool,string> check,string? report)
    {
        bool Near(double x,double y,double tolerance=1e-9)=>Math.Abs(x-y)<=tolerance*Math.Max(1,Math.Max(Math.Abs(x),Math.Abs(y)));
        var solver=new Solver();var p=VolnaComparisonExamples.Oreshko();string before=JsonSerializer.Serialize(p,ProjectData.Json);
        check(Validation.Errors(p).Count==0,"volna comparison Oreshko accepts equal Href/Hlower without fabricating K0");
        var r=solver.Run(p);var d=r.VolnaComparison!;
        check(r.ModelVersion==VolnaComparisonSolver.Version&&!r.HasMassBalance&&r.Method1997==null,"volna comparison has independent model identity and diagnostics");
        check(before==JsonSerializer.Serialize(p,ProjectData.Json),"volna comparison preserves all project inputs exactly");
        check(Near(d.BreachWidth,12)&&Near(d.SourcePeakDischarge,.375*12*Math.Sqrt(19.62)*Math.Pow(1.1,1.5)),"volna comparison explicit rectangular weir rule and Ep width semantics");
        check(r.Warnings.Any(w=>w.Contains("Hв=Hб0"))&&r.Warnings.Any(w=>w.Contains("не доказано")),"volna comparison discloses singular original K0 and unproven equivalence");
        check(Near(d.EmptyingHours!.Value,VolnaComparisonSolver.EmptyingHours(d.ReleasedVolumeMillion,d.SourcePeakDischarge,d.ReservoirShape)),"volna comparison Tc uses requested 4.324 branch");
        var profile=new RiverSection{Bed=10,NormalDepth=2,LeftWidth=3,RightWidth=7};
        profile.LeftBank.Add(new(){Distance=6,Elevation=14});
        profile.LeftBank.Add(new(){Distance=12,Elevation=18});
        profile.RightBank.Add(new(){Distance=21,Elevation=16});
        var fit=ValleyShapeEstimate.Fit(profile);
        check(Near(fit.K,1)&&fit.Levels==2&&Near(fit.MaxDepth,6)&&fit.MaxErrorPercent<1e-8,"K from unequal banks, interpolation and common measured range");
        profile.RightBank.Clear();
        bool missing=false;
        try { ValleyShapeEstimate.Fit(profile); } catch(ArgumentException) { missing=true; }
        check(missing,"K requires surveyed heights on both sides");
        check(r.Sections.All(s=>s.FloodDurationHours==s.RecessionHours-s.ArrivalHours)&&new SectionResult{ArrivalHours=1}.FloodDurationHours==null,"duration requires both front and tail");
        var supplied=p.CopyInputs();
        supplied.VolnaComparison.ReferenceSourceDischarge=297.15;
        supplied.VolnaComparison.SourceProvenance="Орешко, контроль";
        var audit=solver.Run(supplied).VolnaComparison!;
        check(audit.SourcePeakDischarge==297.15&&audit.WeirDischarge==d.SourcePeakDischarge&&Near(audit.WeirDeviationPercent!.Value,100*(d.SourcePeakDischarge/297.15-1)),"external Q retains independently computed source and deviation");
        var differentLower=p.CopyInputs();differentLower.LowerDepth=5.5;var cut=solver.Run(differentLower);
        check(Near(cut.VolnaComparison!.ReleasedVolumeMillion,11.6*(1-5d/6)),"volna comparison equation14 cutoff uses first morphological section depth not zero-section depth");
        check(r.Sections.All(s=>s.ArrivalHours<=s.PeakHours&&s.PeakHours<=s.RecessionHours),"volna comparison never sorts inconsistent event times");
        foreach(var (s,input) in r.Sections.Zip(p.Sections))
        {
            double qb=input.NormalDepth*(input.LeftWidth+input.RightWidth)*input.InitialVelocity/((input.VolnaShape+1)*1.55);
            check(Near(s.MaxDischarge,2*d.ReleasedVolumeMillion*1000/(3.6*(s.RecessionHours!.Value-s.ArrivalHours!.Value))+qb),"volna comparison equation34 "+s.Name);
            check(Near(s.MaxDepth,input.NormalDepth*Math.Pow(1.51*s.MaxDischarge/qb,1/(input.VolnaShape+1.667))),"volna comparison new reading equation36 Np not Nr "+s.Name);
            check(Near(s.MaxVelocity,Math.Sqrt(9.81*s.MaxDepth/(2*(input.VolnaShape+1))))&&Near(s.MethodFloodWidth!.Value,(input.LeftWidth+input.RightWidth)*Math.Pow(s.MaxDepth/input.NormalDepth,input.VolnaShape)),"volna comparison equations4 51 53 "+s.Name);
        }
        var higher=p.CopyInputs();higher.ReservoirLevel+=1;var high=solver.Run(higher);
        check(high.VolnaComparison!.SourcePeakDischarge>d.SourcePeakDischarge&&r.Sections.Zip(high.Sections).All(v=>v.Second.MaxDischarge>v.First.MaxDischarge&&v.Second.MaxVelocity>v.First.MaxVelocity&&v.Second.MaxDepth>v.First.MaxDepth),"volna comparison physical plus one metre increases Q V H without fixed source");
        var moved=p.CopyInputs();moved.ReservoirLevel+=100;moved.DamBed+=100;moved.SillElevation+=100;foreach(var s in moved.Sections){s.Bed+=100;foreach(var b in s.LeftBank.Concat(s.RightBank))b.Elevation+=100;}var shifted=solver.Run(moved);
        check(Near(d.SourcePeakDischarge,shifted.VolnaComparison!.SourcePeakDischarge)&&r.Sections.Zip(shifted.Sections).All(v=>Near(v.First.MaxDischarge,v.Second.MaxDischarge)&&Near(v.First.MaxVelocity,v.Second.MaxVelocity)&&Near(v.First.MaxDepth,v.Second.MaxDepth)&&Near(v.Second.MaxLevel-v.First.MaxLevel,100)&&Near(v.First.PeakHours,v.Second.PeakHours)&&Near(v.First.ArrivalHours!.Value,v.Second.ArrivalHours!.Value)&&Near(v.First.RecessionHours!.Value,v.Second.RecessionHours!.Value)),"volna comparison common datum translation preserves hydraulics and all times");
        foreach(string fixture in new[]{"closed","at-sill","below-sill"})
        {
            var zero=p.CopyInputs();if(fixture=="closed")zero.VolnaComparison.WidthFraction=0;else zero.ReservoirLevel=zero.SillElevation-(fixture=="below-sill"?.1:0);var stopped=solver.Run(zero);
            check(stopped.ReleasedVolume==0&&stopped.VolnaComparison!.SourcePeakDischarge==0&&stopped.VolnaComparison.EmptyingHours==null&&stopped.Sections.All(s=>s.ArrivalHours==null&&s.RecessionHours==null&&s.WavePeakHours==null&&s.WaveHeight==0),"volna comparison no invented wave events "+fixture);
        }
        var linked=p.CopyInputs();linked.ReservoirReferenceLevel=p.ReservoirLevel;linked.ReservoirLevel+=1;var withVolume=solver.Run(linked);
        check(Near(withVolume.VolnaComparison!.AccidentVolumeMillion,13.92)&&linked.ReservoirVolume==11.6&&Near(withVolume.Source.EffectiveReservoirVolume,13.92),"volna comparison explicit linear volume linkage and unchanged reference input");
        var half=p.CopyInputs();half.VolnaComparison.WidthFraction/=2;var halved=solver.Run(half);
        check(Near(halved.VolnaComparison!.SourcePeakDischarge,d.SourcePeakDischarge/2)&&Near(halved.VolnaComparison.EmptyingHours!.Value,d.EmptyingHours!.Value*2),"volna comparison Ep halves weir flow and doubles Tc not reservoir volume");
        var sourced=p.CopyInputs();sourced.VolnaComparison.ReferenceSourceDischarge=297.15;sourced.VolnaComparison.SourceProvenance="Ot_GU Орешко Волга 28.08.2026, Q0; заданный вход для условной сверки";var conditional=solver.Run(sourced);
        check(conditional.VolnaComparison!.SourcePeakDischarge==297.15&&conditional.Warnings.Any(w=>w.Contains("НЕ пересчитывается")),"volna comparison external Q0 is explicit provenance-labelled input");
        check(r.Sections.All(s=>s.DepthHistory.Count==0&&s.FlowHistory.Count==0)&&r.Isolines.Count>0&&r.DryingContours.Count>0&&r.BreachFlow.Count==0,"volna comparison geometric isolines and drying contours do not fabricate a hydrograph");
        var inactive=p.CopyInputs();inactive.Method1997.AreaFraction=.99;inactive.Method1997.ReferenceDepth=1000;foreach(var s in inactive.Sections){s.MethodShape=9;s.MethodConnection=90;s.MethodCoefficientSource="Inactive old model fields";}var isolated=solver.Run(inactive);
        check(Near(isolated.VolnaComparison!.SourcePeakDischarge,d.SourcePeakDischarge)&&isolated.Sections.Zip(r.Sections).All(v=>Near(v.First.MaxDepth,v.Second.MaxDepth)),"volna comparison never reuses old methodological coefficients");
        var rg=Examples.ThreeSections();var rgResult=solver.Run(rg);rg.VolnaComparison.WidthFraction=.9;foreach(var s in rg.Sections){s.VolnaShape=8;s.VolnaConnection=90;}var rgAgain=solver.Run(rg);
        check(rgResult.Sections.Zip(rgAgain.Sections).All(v=>Near(v.First.MaxDischarge,v.Second.MaxDischarge)&&Near(v.First.MaxDepth,v.Second.MaxDepth)),"volna comparison fields cannot change RG1D results");
        var old=Method1997Examples.Control();var oldResult=solver.Run(old);old.VolnaComparison.WidthFraction=.8;foreach(var s in old.Sections)s.VolnaShape=8;var oldAgain=solver.Run(old);
        check(oldResult.Sections.Zip(oldAgain.Sections).All(v=>Near(v.First.MaxDepth,v.Second.MaxDepth))&&oldResult.Method1997!.EmptyingHours==oldAgain.Method1997!.EmptyingHours,"volna comparison leaves previous 1997 solver unchanged");
        var history=CalculationRecord.Create(p,r);p.CalculationHistory.Add(history);var copy=p.Copy();
        check(copy.SchemaVersion==1&&copy.VolnaComparison.WidthFraction==.1&&copy.Sections[0].VolnaCoefficientSource.Length>0&&copy.CalculationHistory[0].Input.CalculationHistory.Count==0&&history.BalanceErrorPercent==null,"volna comparison schema-one coefficients snapshot and undefined balance round trip");
        check(CalculationRecord.Create(p,null,"failure").ModelVersion==VolnaComparisonSolver.Version,"volna comparison failed history retains correct model identity");
        var legacy=JsonNode.Parse(JsonSerializer.Serialize(Examples.ThreeSections(),ProjectData.Json))!;legacy.AsObject().Remove("VolnaComparison");foreach(var s in legacy["Sections"]!.AsArray()){s!.AsObject().Remove("VolnaShape");s.AsObject().Remove("VolnaConnection");s.AsObject().Remove("VolnaCoefficientSource");}
        var loaded=legacy.Deserialize<ProjectData>(ProjectData.Json)!;check(loaded.SchemaVersion==1&&loaded.CalculationMode==CalculationModes.Rg1D&&loaded.VolnaComparison!=null&&Validation.Errors(loaded).Count==0,"volna comparison legacy projects stay RG1D and receive safe inactive defaults");
        void Rejected(Action<ProjectData> change,string name){var bad=VolnaComparisonExamples.Oreshko();change(bad);check(Validation.Errors(bad).Count>0,"volna comparison rejects "+name);}
        Rejected(x=>x.VolnaComparison.ReferenceSourceDischarge=297.15,"unattributed external source");Rejected(x=>x.Sections[0].VolnaCoefficientSource="","unattributed shape");Rejected(x=>x.VolnaComparison.WidthFraction=10,"percent as width fraction");Rejected(x=>x.VolnaComparison.WidthFraction=double.NaN,"nonfinite input");Rejected(x=>x.VolnaComparison=null!,"missing settings");Rejected(x=>x.Sections[0].VolnaConnection=0,"zero connection coefficient");Rejected(x=>x.Zones.AlternativeVelocity=double.NaN,"nonfinite optional velocity criterion");Rejected(x=>x.FormationMinutes=1,"finite breach formation time");Rejected(x=>x.Sections[1].Distance=x.Sections[0].Distance,"duplicate distance");
        bool cancelled=false;using(var token=new CancellationTokenSource()){token.Cancel();try{solver.Run(VolnaComparisonExamples.Oreshko(),cancellation:token.Token);}catch(OperationCanceledException){cancelled=true;}}check(cancelled,"volna comparison supports cancellation before computation");
        var istra=Istra(false);var istraComputed=solver.Run(istra);var istraKnown=solver.Run(Istra(true));
        double wci=731*(1-Math.Pow(6.86/10.3,10.3*265/731));
        check(Math.Abs(VolnaComparisonSolver.EmptyingHours(wci,7964.49,10.3*265/731)-35.75)<.005,"volna comparison Istra Tc reference 35.75h with documented external Q0");
        double wc6=3350*(1-Math.Pow(15d/18,18d*1000/3350));
        check(Math.Abs(VolnaComparisonSolver.EmptyingHours(wc6,3953,18d*1000/3350)-207.11)<.01,"volna comparison Test1_6 Tc reference 207.11h with supplied Q0 only");
        double[] tails={35.77,45.19,52.41,57.97,67.97};
        check(istraKnown.Sections.Select((s,i)=>Math.Abs(s.RecessionHours!.Value-tails[i])<.015).All(v=>v),"volna comparison Istra independent tail propagation within reference rounding");
        if(report!=null)
        {
            var references=new[]{new{Q=306.95,H=6.82,V=4.59,Front=0d,Peak=.05,Tail=11.2},new{Q=303.69,H=6.78,V=4.61,Front=.04,Peak=.41,Tail=11.59},new{Q=298.67,H=6.73,V=4.59,Front=.08,Peak=.83,Tail=12.04}};
            var irefs=new[]{new{Q=10711.60,H=7.25,V=4.40,Front=.01,Peak=.02,Tail=35.77},new{Q=8672.84,H=8.27,V=4.37,Front=2.07,Peak=5.61,Tail=45.19},new{Q=7950.99,H=9.47,V=5.23,Front=3.67,Peak=10.44,Tail=52.41},new{Q=8253.04,H=9.86,V=5.31,Front=4.69,Peak=14.61,Tail=57.97},new{Q=7491.75,H=7.03,V=4.84,Front=6.66,Peak=22.85,Tail=67.97}};
            object Comparison(SimulationResult output,object reference)
            {
                var expected=JsonSerializer.SerializeToElement(reference).EnumerateArray().ToArray();
                object Delta(double actual,double target)=>new{Actual=actual,Reference=target,Difference=actual-target,Percent=target==0?(double?)null:100*(actual/target-1)};
                return new{output.ModelVersion,Input=output.Source,output.VolnaComparison,Rows=output.Sections.Select((s,i)=>new{s.Name,Q=Delta(s.MaxDischarge,expected[i].GetProperty("Q").GetDouble()),H=Delta(s.MaxDepth,expected[i].GetProperty("H").GetDouble()),V=Delta(s.MaxVelocity,expected[i].GetProperty("V").GetDouble()),Front=Delta(s.ArrivalHours!.Value,expected[i].GetProperty("Front").GetDouble()),Crest=Delta(s.PeakHours,expected[i].GetProperty("Peak").GetDouble()),Tail=Delta(s.RecessionHours!.Value,expected[i].GetProperty("Tail").GetDouble()),s.MaxLevel}),Reference=reference};
            }
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(report))!);
            File.WriteAllText(report,JsonSerializer.Serialize(new{Notes="Diagnostic deviations only; 5% acceptance not approved. K is inferred from reference H/V, Nr=Kgm is a hypothesis; V agreement is not independent validation. No fitted corrections.",Oreshko=new{ReferenceSourceDischarge=297.15,SourceDeviationPercent=100*(d.SourcePeakDischarge/297.15-1),ComputedSource=Comparison(r,references),ExternalSource=Comparison(conditional,references)},Istra=new{ReferenceSourceDischarge=7964.49,SourceDeviationPercent=100*(istraComputed.VolnaComparison!.SourcePeakDischarge/7964.49-1),ComputedSource=Comparison(istraComputed,irefs),ExternalSource=Comparison(istraKnown,irefs)},Test1_6=new{Status="Tc component only: full 23-section primary data unavailable",Tc=VolnaComparisonSolver.EmptyingHours(wc6,3953,18d*1000/3350),ReferenceTc=207.11},Test1_7=new{Status="Not checked: full 30-section primary input/output unavailable; no synthetic replacement"}},new JsonSerializerOptions{WriteIndented=true}));
        }
    }
    private static ProjectData Istra(bool externalSource)
    {
        var p=new ProjectData{Name="Истра_тест1 · диагностическая сверка",CalculationMode=CalculationModes.VolnaComparison,ReservoirLevel=92.10,DamBed=81.80,ReservoirVolume=731,ReservoirArea=265,SillElevation=88.66,LowerDepth=5.5,LowerWidth=1000,LowerVelocity=1,FormationMinutes=0};
        p.VolnaComparison.ReferenceDepth=10.3;p.VolnaComparison.ReservoirWidth=2500;p.VolnaComparison.WidthFraction=.5;
        if(externalSource){p.VolnaComparison.ReferenceSourceDischarge=7964.49;p.VolnaComparison.SourceProvenance="Ot_GU Истра_тест1 02.02.2024 21.0, строка 0: Q0=7964.49. Условная сверка, не проверка источника.";}
        double[] x={100,34000,60000,80000,116000},level={77.30,74.93,73.47,72.04,71.07},depth={3.60,4.21,4.61,5.77,4.07},width={900,550,550,700,1000},left={450,250,275,350,500},h={7.25,8.27,9.47,9.86,7.03},v={4.40,4.37,5.23,5.31,4.84};
        for(int i=0;i<x.Length;i++)p.Sections.Add(new(){Name="Створ "+(i+1),Distance=x[i],Bed=level[i]-depth[i],NormalDepth=depth[i],LeftWidth=left[i],RightWidth=width[i]-left[i],InitialVelocity=1,VolnaShape=9.81*h[i]/(2*v[i]*v[i])-1,VolnaConnection=1.3,VolnaCoefficientSource="K восстановлен из H/V эталона по (53), не независимая проверка V. Nр=Kgm=1.3 — гипотеза. Профили в этом тесте не заданы: зоны не сверяются."});
        return p;
    }
}
