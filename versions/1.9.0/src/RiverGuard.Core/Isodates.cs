namespace RiverGuard.Core;

public sealed class IsodateSettings : Observable
{
    private double leftDepth=1,rightDepth=1,leftVelocity=1,rightVelocity=1,timeStep=2;
    public double LeftDepthStep {get=>leftDepth;set=>Set(ref leftDepth,value);}
    public double RightDepthStep {get=>rightDepth;set=>Set(ref rightDepth,value);}
    public double LeftVelocityStep {get=>leftVelocity;set=>Set(ref leftVelocity,value);}
    public double RightVelocityStep {get=>rightVelocity;set=>Set(ref rightVelocity,value);}
    public double TimeStepHours {get=>timeStep;set=>Set(ref timeStep,value);}
    public static List<string> Errors(ProjectData p)
    {
        if(p.Isodates==null)return new(){"Отсутствуют настройки изодат."};
        var s=p.Isodates;var errors=new List<string>();
        if(new[]{s.LeftDepthStep,s.RightDepthStep,s.LeftVelocityStep,s.RightVelocityStep,s.TimeStepHours}.Any(v=>!double.IsFinite(v)||v<.001||v>10000))errors.Add("Шаги изодат должны быть конечными, от 0,001 до 10 000 в указанных единицах.");
        if(p.Sections!=null&&p.Sections.Any(v=>v?.ActualDryingHours is double h&&(!double.IsFinite(h)||h<=0||h>100000)))errors.Add("Фактическая продолжительность осушения: пусто либо конечное положительное число не более 100 000 ч.");
        return errors;
    }
}
public sealed class DryingContour
{
    public string Section {get;set;}="";
    public string Bank {get;set;}="";
    public double CalculatedHours {get;set;}
    public double ActualHours {get;set;}
    public double Distance {get;set;}
    public bool IsBoundary {get;set;}
}
// Геометрическая постобработка, не новый гидродинамический расчёт.
public static class IsodateAnalysis
{
    public static void ApplyDynamic(SimulationResult result)
    {
        foreach(var row in result.Sections)
        {
            if(row.ArrivalHours==null||row.DepthHistory.Count<2)continue;
            var input=result.Source.Sections.Single(s=>s.Name==row.Name);var geometry=new SectionGeometry(input,Math.Max(40,row.MaxDepth+10));
            if(input.ActualDryingHours.HasValue&&row.DrainageHours is not >0)result.Warnings.Add(row.Name+": фактическая длительность не масштабирует незавершённый спад RG-1D; сохранены времена доступной истории.");
            double end=Math.Max(0,row.DepthHistory[^1].X-row.LevelPeakHours),step=result.Source.Isodates.TimeStepHours;
            if(end/step>10000)throw new ArgumentException("Слишком много временных изодат; увеличьте шаг времени.");
            var times=new List<double>{0};for(int i=1;i*step<end-1e-10;i++)times.Add(i*step);if(end>0)times.Add(end);
            foreach(double t in times)
            {
                double target=row.LevelPeakHours+t;int hi=row.DepthHistory.FindIndex(v=>v.X>=target);if(hi<0)hi=row.DepthHistory.Count-1;int lo=Math.Max(0,hi-1);var a=row.DepthHistory[lo];var b=row.DepthHistory[hi];double f=b.X>a.X?Math.Clamp((target-a.X)/(b.X-a.X),0,1):0;
                var edge=geometry.Extent(input.Bed+a.Y+(b.Y-a.Y)*f);double actual=row.DrainageHours is >0&&input.ActualDryingHours is double hours?t/row.DrainageHours.Value*hours:t;
                result.DryingContours.Add(new(){Section=row.Name,Bank="Левый",CalculatedHours=t,ActualHours=actual,Distance=edge.Left,IsBoundary=t==0||t==end});result.DryingContours.Add(new(){Section=row.Name,Bank="Правый",CalculatedHours=t,ActualHours=actual,Distance=edge.Right,IsBoundary=t==0||t==end});
            }
            if(result.DryingContours.Count>100000)throw new ArgumentException("Более 100 000 временных контуров: увеличьте время изодаты.");
        }
        result.Warnings.Add("Временные контуры RG-1D получены из рассчитанной истории уровня. Последняя точка — конец доступной истории, не обязательно полное осушение. Фактическая длительность масштабирует диагностическое время только при определённом спаде и не изменяет гидравлику.");
    }
    public static IEnumerable<double> Levels(double maximum,double step)
    {
        if(!double.IsFinite(maximum)||maximum<0||!double.IsFinite(step)||step<=0)throw new ArgumentException("Недопустимые уровни изодат.");
        if(maximum/step>10000)throw new ArgumentException("Слишком мелкий шаг изодат: более 10 000 линий на берег. Увеличьте шаг.");
        yield return maximum;
        for(int i=(int)Math.Floor(maximum/step);i>=1;i--){double value=i*step;if(value<maximum-1e-10)yield return value;}
        if(maximum>0)yield return 0;
    }
    public static void Apply(SimulationResult result)
    {
        var errors=IsodateSettings.Errors(result.Source);if(errors.Count>0)throw new ArgumentException(string.Join("\n",errors));
        if(!CalculationModes.IsAlgebraic(result.Source.CalculationMode))return;
        result.Isolines.Clear();result.DryingContours.Clear();var options=result.Source.Isodates;
        if(result.VolnaComparison?.NoAccident==true)return;
        foreach(var row in result.Sections)
        {
            var s=result.Source.Sections.Single(v=>v.Name==row.Name);var geometry=new SectionGeometry(s,Math.Max(40,row.MaxDepth+10));
            double? duration=row.RecessionHours is double tail&&tail>row.PeakHours?tail-row.PeakHours:null;row.DrainageHours=duration;
            foreach(bool left in new[]{true,false})
            {
                string bank=left?"Левый":"Правый";double depthStep=left?options.LeftDepthStep:options.RightDepthStep,velocityStep=left?options.LeftVelocityStep:options.RightVelocityStep;
                double Radius(double depth){var edge=geometry.Extent(row.MaxLevel-depth);return left?edge.Left:edge.Right;}
                foreach(double depth in Levels(row.MaxDepth,depthStep))
                {
                    double velocity=row.MaxDepth>0?row.MaxVelocity*depth/row.MaxDepth:0;
                    double? dry=duration.HasValue&&row.WaveHeight>0&&depth<=row.WaveHeight+1e-10?depth/(row.WaveHeight/duration.Value):null;
                    result.Isolines.Add(new(){Section=row.Name,Bank=bank,Kind="Глубина",Depth=depth,Distance=Radius(depth),Velocity=velocity,DryingHours=dry});
                }
                foreach(double velocity in Levels(row.MaxVelocity,velocityStep))
                {
                    double depth=row.MaxVelocity>0?row.MaxDepth*velocity/row.MaxVelocity:0;
                    result.Isolines.Add(new(){Section=row.Name,Bank=bank,Kind="Скорость",Depth=depth,Distance=Radius(depth),Velocity=velocity});
                }
                if(duration.HasValue&&row.WaveHeight>0)
                {
                    double total=duration.Value,actual=s.ActualDryingHours??total;
                    if(total/options.TimeStepHours>10000)throw new ArgumentException(s.Name+": более 10 000 временных изодат на берег; увеличьте время изодаты.");
                    var times=new List<double>{0};for(int i=1;i*options.TimeStepHours<total-1e-10;i++)times.Add(i*options.TimeStepHours);times.Add(total);
                    foreach(double time in times)result.DryingContours.Add(new(){Section=row.Name,Bank=bank,CalculatedHours=time,ActualHours=time/total*actual,Distance=Radius(row.WaveHeight*time/total),IsBoundary=time==0||time==total});
                }
                if(result.Isolines.Count+result.DryingContours.Count>100000)throw new ArgumentException("Слишком много изодат в проекте (более 100 000). Увеличьте шаги.");
            }
        }
        result.Warnings.Add("Изодаты — отдельная геометрическая постобработка по ТЗ: V(R)=Vmax·h(R)/Hmax, Vосуш=Hг/(Tх−Tг). Время отсчитывается от гребня; фактическая длительность по умолчанию равна расчётной. Последняя точка — точное возвращение к бытовому берегу: неизвестное правило «Волны» для остаточных 0,5–2,5 м НЕ восстановлено. Гидрограф и динамический баланс из этого не следуют.");
    }
}
