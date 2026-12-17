namespace RiverGuard.Core;

public static class VolnaComparisonExamples
{
    public static ProjectData Oreshko()
    {
        var p=Examples.ThreeSections();p.Name="Орешко · сопоставление с Волной (не валидация)";p.CalculationMode=CalculationModes.VolnaComparison;
        p.VolnaComparison.ReferenceDepth=5;p.VolnaComparison.ReservoirWidth=120;p.VolnaComparison.WidthFraction=.1;
        double[] h={6.82,6.78,6.73},v={4.59,4.61,4.59};
        for(int i=0;i<p.Sections.Count;i++)
        {
            var s=p.Sections[i];s.VolnaShape=9.81*h[i]/(2*v[i]*v[i])-1;s.VolnaConnection=1;
            s.VolnaCoefficientSource="K восстановлен обратной формулой (53) из округлённых H/V отчёта «Орешко Волга», Волна 25.0, 28.08.2026. Это НЕ независимая проверка V. Nр=1 — гипотеза соответствия Kgm=1, таблица Nр отсутствует.";
        }
        p.Notes="Диагностическое сопоставление по имеющимся документам. K восстановлен из эталонных H/V, не из геометрии. Nр=Kgm — непроверенная гипотеза. Q₀ вычисляется по водосливу, НЕ подставлен из отчёта. Совпадение с «Волной» не обещается. Автор приложения: Apdulium-beep.";
        return p;
    }
}
