using RiverGuard.Core;

namespace RiverGuard;

public static partial class ExportService
{
    private static string[] ResultHeaders(SimulationResult r)=>r.HasMassBalance?Headers:new[]{"Створ","L, м","Zг, м","H, м","Hг, м","Qг, м³/с","V (53), м/с","Фронт, ч","Гребень, ч","Хвост, ч"};
    private static string ReportDiagnostics(SimulationResult r)
    {
        if(r.HasMassBalance)return Diagnostics(r);
        if(r.VolnaComparison is { } comparison)return $"{r.ModelVersion}. Баланс массы, сетка и временные ряды не вычисляются (не 0 %). Nв={F(comparison.ReservoirShape)}, W при аварии={F(comparison.AccidentVolumeMillion)} млн м³, Wс={F(comparison.ReleasedVolumeMillion)} млн м³, Bбр={F(comparison.BreachWidth)} м, H над порогом={F(comparison.HeadOverSill)} м, Q₀={F(comparison.SourcePeakDischarge)} м³/с, Tс={F(comparison.EmptyingHours)} ч, H0={F(comparison.ZeroDepth)} м. {comparison.SourceRule}. Источник: {comparison.SourceProvenance}. K₀ по логарифмам не вычисляется: прямоугольный источник. {VolnaComparisonSolver.Limitations}";
        var d=r.Method1997??throw new InvalidOperationException("Отсутствует диагностика методики.");
        return $"{r.ModelVersion}. Баланс массы, сетка и временные ряды не вычисляются (не 0 %). Nв={F(d.ReservoirShape)}, K0=Kп={F(d.ValleyShape)}, Aп={F(d.BreachCoefficient)}, Wвр={F(d.AccidentVolumeMillion)} млн м³, Wс={F(d.ReleasedVolumeMillion)} млн м³; Hс={F(d.SourceFlowDepth)} м, Vс={F(d.SourceVelocity)} м/с, Qс={F(d.SourcePeakDischarge)} м³/с, Tс={F(d.EmptyingHours)} ч; H0={F(d.ZeroDepth)} м; итераций {d.Iterations}. Это экспериментальная транскрипция, а не аттестованная «Волна».";
    }
    private static double Shape(ProjectData p,RiverSection s)=>p.CalculationMode==CalculationModes.VolnaComparison?s.VolnaShape:s.MethodShape;
    private static double Connection(ProjectData p,RiverSection s)=>p.CalculationMode==CalculationModes.VolnaComparison?s.VolnaConnection:s.MethodConnection;
    private static string CoefficientSource(ProjectData p,RiverSection s)=>p.CalculationMode==CalculationModes.VolnaComparison?s.VolnaCoefficientSource:s.MethodCoefficientSource;
    private static List<(string Label,object Value)> ComparisonParameterCells(ProjectData p)
    {
        var m=p.VolnaComparison;
        var rows=new List<(string,object)>{("Расчётный режим",p.CalculationMode),("Hв: опорная глубина для Nв, м",m.ReferenceDepth),("Вв: ширина водохранилища, м",m.ReservoirWidth),("Ер: доля ширины (не площади)",m.WidthFraction),("Bбр=Ер·Вв, м",m.BreachWidth),("Уровень при аварии, м",p.ReservoirLevel),("Дно у плотины, м",p.DamBed),("Глубина Hр при аварии, м",p.ReservoirDepth),("Порог P над дном, м",p.SillElevation-p.DamBed),("Объём W при аварии, млн м³",p.EffectiveReservoirVolume),("Опорный/заданный объём, млн м³",p.ReservoirVolume),("Площадь Sв, км²",p.ReservoirArea),("Hб0, м",p.LowerDepth),("Вб0, м",p.LowerWidth),("Vб0, м/с",p.LowerVelocity),("Источник Q₀",m.ReferenceSourceDischarge.HasValue?"Задан из отчёта: "+m.SourceProvenance:"Водослив, m=0,375; Mat_model.pdf, чтение H=Hр−P"),("Исполнитель",p.Executor),("Номер гидроузла",p.HydroUnitNumber)};
        if(m.ReferenceSourceDischarge is double q)rows.Add(("Заданный Q₀, м³/с (не результат формулы)",q));
        if(p.ReservoirReferenceLevel is double z)rows.Add(("Опорный уровень объёма, м",z));
        foreach(var s in p.Sections){rows.Add((s.Name+" · K отдельной модели",s.VolnaShape));rows.Add((s.Name+" · Nр отдельной модели",s.VolnaConnection));rows.Add((s.Name+" · обоснование K/Nр",s.VolnaCoefficientSource));}
        return rows;
    }
}
