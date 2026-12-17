using System.Diagnostics;

namespace RiverGuard.Core;

// Отдельный режим: не изменяет транскрипцию 1.7/1.8 и не запускает чужой EXE.
public sealed class VolnaComparisonSettings : Observable
{
    private double referenceDepth=10,reservoirWidth=400,widthFraction=.1;
    private double? referenceSourceDischarge;
    private string sourceProvenance="";
    public double ReferenceDepth {get=>referenceDepth;set=>Set(ref referenceDepth,value);}
    public double ReservoirWidth {get=>reservoirWidth;set{Set(ref reservoirWidth,value);Notify(nameof(BreachWidth));}}
    public double WidthFraction {get=>widthFraction;set{Set(ref widthFraction,value);Notify(nameof(BreachWidth));}}
    public double? ReferenceSourceDischarge {get=>referenceSourceDischarge;set=>Set(ref referenceSourceDischarge,value);}
    public string SourceProvenance {get=>sourceProvenance;set=>Set(ref sourceProvenance,value);}
    [System.Text.Json.Serialization.JsonIgnore] public double BreachWidth=>ReservoirWidth*WidthFraction;
}

public sealed class VolnaComparisonDiagnostics
{
    public string SourceRule {get;set;}="";
    public string SourceProvenance {get;set;}="";
    public double ReservoirShape {get;set;}
    public double AccidentVolumeMillion {get;set;}
    public double ReleasedVolumeMillion {get;set;}
    public double BreachWidth {get;set;}
    public double HeadOverSill {get;set;}
    public double? WeirDischarge {get;set;}
    public double? WeirDeviationPercent {get;set;}
    public double SourcePeakDischarge {get;set;}
    public double? EmptyingHours {get;set;}
    public double? ZeroDepth {get;set;}
    public bool NoAccident {get;set;}
    public int Iterations {get;set;}
    public int FrontCorrections {get;set;}
    public int SubsequentCorrections {get;set;}
}

public sealed class VolnaComparisonSolver
{
    public const string Version="RG-Volna / experimental 1";
    public const string Limitations="Отдельная экспериментальная модель для сопоставления с «Волной», не её расчётный движок и не аттестованный аналог. Источник — прямоугольный водослив по Mat_model.pdf с явным чтением H=Hр−P; распространение — формулы «Заря-97» из предоставленной расшифровки. Совпадение с «Волной» не доказано. Эмпирическая подгонка не применяется.";
    public static double EmptyingHours(double releasedMillion,double discharge,double shape)
    {
        if(!double.IsFinite(releasedMillion)||!double.IsFinite(discharge)||!double.IsFinite(shape)||releasedMillion<=0||discharge<=0||shape<=0)throw new ArgumentOutOfRangeException(nameof(discharge),"Для Tс нужны положительные конечные Wс, Qс, Nв.");
        double value=releasedMillion*1000/(3.6*discharge)*4.324/Math.Pow(shape,.667);
        if(!double.IsFinite(value)||value<=0)throw new ArgumentException("Переполнение времени опорожнения.");
        return value;
    }
    public static List<string> Errors(ProjectData p)
    {
        var errors=new List<string>();
        if(p.VolnaComparison==null||p.Zones==null||p.Sections==null){errors.Add("Отсутствуют настройки отдельной модели, зоны или створы.");return errors;}
        var m=p.VolnaComparison;
        if(p.Scenario!=ScenarioMode.Breach||p.FormationMinutes!=0)errors.Add("Отдельная модель поддерживает мгновенный прорыв: механизм «Прорыв плотины», формирование 0 мин.");
        if(p.UseDestructionFraction)errors.Add("Отключите долю длины плотины RG-1D. Здесь ширина Bбр=Ер·Вв задаётся отдельно.");
        if(new[]{m.ReferenceDepth,m.ReservoirWidth,m.WidthFraction,p.ReservoirLevel,p.DamBed,p.ReservoirVolume,p.ReservoirArea,p.SillElevation,p.LowerDepth,p.LowerWidth,p.LowerVelocity,p.EvacuationHours}.Any(v=>!double.IsFinite(v)))errors.Add("Все параметры должны быть конечными числами.");
        if(m.ReferenceDepth<=0||m.ReservoirWidth<=0||p.LowerDepth<=0||p.LowerWidth<=0||p.LowerVelocity<=0||p.ReservoirVolume<=0||p.ReservoirArea<=0||p.ReservoirDepth<=0)errors.Add("Глубины, ширины, бытовая скорость, объём и площадь должны быть положительными.");
        if(m.WidthFraction<0||m.WidthFraction>1)errors.Add("Ер — доля ширины водохранилища от 0 до 1; не процент и не доля площади.");
        if(p.SillElevation<p.DamBed)errors.Add("Порог не может находиться ниже дна у плотины.");
        if(p.ReservoirReferenceLevel.HasValue&&(!double.IsFinite(p.ReservoirReferenceLevel.Value)||p.EffectiveReservoirVolume<=0||!double.IsFinite(p.EffectiveReservoirVolume)))errors.Add("Проверьте опорный уровень и пересчитанный объём W=Wоп+S·(Z−Zоп).");
        if(p.LowerBedElevation.HasValue&&(!double.IsFinite(p.LowerBedElevation.Value)||Math.Abs(p.LowerBedElevation.Value-p.DamBed)>1e-8))errors.Add("В этой реализации дно нулевого створа совпадает с дном у плотины; независимый перепад не реализован.");
        if(m.ReferenceSourceDischarge.HasValue&&(!double.IsFinite(m.ReferenceSourceDischarge.Value)||m.ReferenceSourceDischarge.Value<=0||string.IsNullOrWhiteSpace(m.SourceProvenance)))errors.Add("Для Q₀ из отчёта укажите положительное конечное значение и точный источник. Это заданный вход, не результат нашей формулы.");
        if(p.EvacuationHours<=0||p.EvacuationHours>4)errors.Add("Порог эвакуации должен быть в (0; 4] ч.");
        if(p.Sections.Count is <1 or >100||p.Sections.Any(s=>s==null)){errors.Add("Нужно от 1 до 100 непустых створов.");return errors;}
        if(p.Sections.Any(s=>string.IsNullOrWhiteSpace(s.Name))||p.Sections.Select(s=>s.Name).Distinct().Count()!=p.Sections.Count)errors.Add("Названия створов должны быть непустыми и различными.");
        double previous=0,previousLevel=p.DamBed+p.LowerDepth;
        foreach(var s in p.Sections.OrderBy(s=>s.Distance))
        {
            if(new[]{s.Distance,s.Bed,s.NormalDepth,s.LeftWidth,s.RightWidth,s.InitialVelocity,s.VolnaShape,s.VolnaConnection}.Any(v=>!double.IsFinite(v))||s.Distance<=previous||s.NormalDepth<=0||s.LeftWidth<=0||s.RightWidth<=0||s.InitialVelocity<=0||s.VolnaShape<0||s.VolnaShape>10||s.VolnaConnection<=0||s.VolnaConnection>100)errors.Add(s.Name+": проверьте расстояние, геометрию, K (0–10), Nр (0–100, не включая 0) и бытовую скорость.");
            if(s.Bed+s.NormalDepth>=previousLevel)errors.Add(s.Name+": бытовые отметки воды должны уменьшаться вниз по реке.");
            if(string.IsNullOrWhiteSpace(s.VolnaCoefficientSource))errors.Add(s.Name+": задайте обоснование K и Nр отдельной модели. Автоматический подбор и таблица Nр не восстановлены.");
            if(s.LeftBank==null||s.RightBank==null){errors.Add(s.Name+": отсутствуют береговые профили.");continue;}
            foreach(var (bank,width) in new[]{(s.LeftBank,s.LeftWidth),(s.RightBank,s.RightWidth)})
            {
                double x=width,z=s.Bed+s.NormalDepth;
                foreach(var point in bank){if(point==null||!double.IsFinite(point.Distance)||!double.IsFinite(point.Elevation)||point.Distance<=x||point.Elevation<z){errors.Add(s.Name+": недопустимый береговой профиль.");break;}x=point.Distance;z=point.Elevation;}
            }
            previous=s.Distance;previousLevel=s.Bed+s.NormalDepth;
        }
        var c=p.Zones;
        if(new[]{c.FloodDepth,c.DangerDepth,c.DestructionDepth,c.AlternativeDepth,c.AlternativeVelocity,c.DestructionArrivalHours}.Any(v=>!double.IsFinite(v)||v<0)||c.FloodDepth>c.DangerDepth||c.DangerDepth>c.DestructionDepth||c.AlternativeDepth<c.FloodDepth||c.DestructionArrivalHours<=0)errors.Add("Недопустимые критерии зон.");
        return errors.Distinct().ToList();
    }
    public SimulationResult Run(ProjectData original,IProgress<double>? progress=null,CancellationToken cancellation=default)
    {
        cancellation.ThrowIfCancellationRequested();var errors=Errors(original);if(errors.Count>0)throw new ArgumentException(string.Join("\n",errors));
        var watch=Stopwatch.StartNew();var p=original.CopyInputs();var m=p.VolnaComparison;
        var sections=p.Sections.OrderBy(s=>s.Distance).ToArray();
        double hr=p.ReservoirDepth,threshold=p.SillElevation-p.DamBed,head=Math.Max(0,hr-threshold);
        double nv=m.ReferenceDepth*p.ReservoirArea/p.ReservoirVolume,volume=p.EffectiveReservoirVolume;
        // W — входной фактический объём либо явно включённая линейная связь, не скрытая подгонка.
        double lower=Math.Max(threshold,sections[0].NormalDepth),wc=hr>lower?volume*(1-Math.Pow(lower/hr,nv)):0; // (14): Hб первого морфоствора
        bool noAccident=m.WidthFraction==0||head==0||wc<=0;
        double weir=noAccident?0:.375*m.BreachWidth*Math.Sqrt(2*9.81)*Math.Pow(head,1.5);
        double qc=noAccident?0:m.ReferenceSourceDischarge??weir;
        double? deviation=!noAccident && m.ReferenceSourceDischarge.HasValue ? 100*(weir/qc-1) : null;
        if(!double.IsFinite(weir)||!double.IsFinite(deviation??0))throw new InvalidOperationException("Проверьте ширину, напор и заданный расход.");
        double? tc=noAccident?null:EmptyingHours(wc,qc,nv);
        if(!double.IsFinite(nv)||nv<=0||!double.IsFinite(volume)||volume<=0||!double.IsFinite(wc)||wc<0||!double.IsFinite(qc)||(!noAccident&&qc<=0))throw new InvalidOperationException("Нечисловые промежуточные параметры источника.");
        var d=new VolnaComparisonDiagnostics{ReservoirShape=nv,AccidentVolumeMillion=volume,ReleasedVolumeMillion=noAccident?0:wc,BreachWidth=m.BreachWidth,HeadOverSill=head,SourcePeakDischarge=qc,EmptyingHours=tc,NoAccident=noAccident,
            WeirDischarge=weir,WeirDeviationPercent=deviation,
            SourceRule=noAccident?"Нет аварийного сброса. Заданный расход не применяется":m.ReferenceSourceDischarge.HasValue?"Q₀ задан из отчёта; не проверка формулы источника":"Q₀=0,375·(Ер·Вв)·√(2g)·(Hр−P)^1,5; Mat_model.pdf, с. 3, 5–6; чтение напора H=Hр−P",
            SourceProvenance=m.ReferenceSourceDischarge.HasValue?m.SourceProvenance:"Mat_model.pdf, исх. №61 от 31.07.2025; интерпретация в docs/volna-comparison.md"};
        var result=new SimulationResult{Source=p,ModelVersion=Version,HasMassBalance=false,VolnaComparison=d,ReleasedVolume=d.ReleasedVolumeMillion*1e6};
        result.Warnings.Add(Limitations);
        result.Warnings.Add(d.SourceRule+". "+d.SourceProvenance);
        result.Warnings.Add("Tс: по ТЗ всегда Wс·10³/(3,6Qс)·4,324/Nв^0,667, без ветвления Kс. H по чтению (36)/(46) с Nп=1,51; Cг по (37)/(47) с Nп·Nр. Точность относительно «Волны» не установлена.");
        result.Warnings.Add(p.ReservoirReferenceLevel.HasValue?"Объём при аварии пересчитан по явно заданному опорному уровню W=Wоп+S·(Z−Zоп).":"Объём W задан независимо от уровня и принят фактическим при аварии. При изменении уровня проверьте W или задайте опорный уровень. Nв вычислен из Hв·Sв/Wв; согласованность опорных данных требует проверки.");
        if(deviation.HasValue)result.Warnings.Add($"Расход по водосливу {weir:F3} м³/с, по отчёту {qc:F3} м³/с. Отклонение от отчёта {deviation:F3} %. Для распространения принят расход из отчёта.");
        if(deviation.HasValue)result.Warnings.Add("ВНИМАНИЕ: Q₀ задан вручную. При изменении уровня, порога или Ер он НЕ пересчитывается. Такой прогон проверяет только дальнейшую цепочку, не источник и не чувствительность Q₀.");
        if(Math.Abs(m.ReferenceDepth-p.LowerDepth)<1e-10)result.Warnings.Add("Hв=Hб0: формула (15) для K₀ сингулярна. Она не используется: выбран отдельный прямоугольный водослив по Mat_model, а не подстановка K₀. Это не доказательство алгоритма «Волны» для этого случая.");
        result.Warnings.Add("Нет гидрографов и динамического баланса. Изодаты и осушение — отдельная геометрическая постобработка по ТЗ, не временной гидродинамический расчёт. Ширины зон — полные расстояния от фарватера; площади — геометрическая схема между створами.");
        if(noAccident)
        {
            result.Warnings.Add("Аварийного сброса нет: закрытая брешь либо уровень не выше порога/нижнего бьефа. Времена аварийной волны и Tс не определены, а не равны нулю.");
            foreach(var s in sections){cancellation.ThrowIfCancellationRequested();double qb=DomesticDischarge(s);result.Sections.Add(new(){Name=s.Name,Distance=s.Distance,InitialDepth=s.NormalDepth,InitialDischarge=qb,MaxDepth=s.NormalDepth,MaxLevel=s.Bed+s.NormalDepth,MaxDischarge=qb,MaxVelocity=s.InitialVelocity,DischargeAtPeak=qb});}
            result.BaseDischarge=DomesticDischarge(sections[0]);result.ElapsedSeconds=watch.Elapsed.TotalSeconds;progress?.Report(1);return result;
        }
        var first=sections[0];double qbFirst=DomesticDischarge(first);
        double h0=first.NormalDepth*Math.Pow(qc/qbFirst,1/(first.VolnaShape+1.667)); // (24): K и Qб первого створа
        if(!double.IsFinite(h0)||h0<=0)throw new InvalidOperationException("Недопустимая глубина нулевого створа (24).");
        d.ZeroDepth=h0;result.BaseDischarge=qbFirst;
        double front0=0,crest0=0,tail0=tc!.Value,distance0=0;
        for(int index=0;index<sections.Length;index++)
        {
            cancellation.ThrowIfCancellationRequested();var s=sections[index];double length=s.Distance-distance0,k=s.VolnaShape,nr=s.VolnaConnection,np=1.51,qb=DomesticDischarge(s);
            double cf=Math.Sqrt(9.81*s.NormalDepth/(k+1)),c0=Math.Sqrt(9.81*h0/(first.VolnaShape+1));
            double tail=tail0+length/(3600*s.InitialVelocity),front=0,peak=0,q=0,h=0,cg=0;bool converged=false;
            for(int iteration=0;iteration<256;iteration++)
            {
                cancellation.ThrowIfCancellationRequested();d.Iterations++;
                front=index==0?front0+2*length/(3600*(c0+cf)):front0+length/(3600*cf);
                if(tail<=front)throw new InvalidOperationException(s.Name+": хвост не позже фронта; цепочка вне области применимости.");
                q=2*wc*1000/(3.6*(tail-front))+qb;
                h=s.NormalDepth*Math.Pow(np*q/qb,1/(k+1.667)); // (36)/(46): чтение нового DOCX, не Nр из старого режима
                cg=s.InitialVelocity/(np*nr)*Math.Pow(h/s.NormalDepth,.667);
                peak=crest0+length/(3600*cg);
                if(index==0&&cg>cf*(1+1e-10)){d.FrontCorrections++;cf=cg;continue;}
                if(index>0&&peak<front-1e-10)
                {
                    // (48) в новом DOCX: Tфi:=Tгi с повтором. Решение фиксированной точки, не сортировка событий.
                    bool corrected=false;
                    for(int correction=0;correction<256;correction++)
                    {
                        cancellation.ThrowIfCancellationRequested();d.SubsequentCorrections++;double previousFront=front;front=peak;
                        if(tail<=front)throw new InvalidOperationException(s.Name+": коррекция фронта вышла за время хвоста.");
                        q=2*wc*1000/(3.6*(tail-front))+qb;h=s.NormalDepth*Math.Pow(np*q/qb,1/(k+1.667));cg=s.InitialVelocity/(np*nr)*Math.Pow(h/s.NormalDepth,.667);peak=crest0+length/(3600*cg);
                        if(Math.Abs(front-peak)<1e-9&&Math.Abs(front-previousFront)<1e-9){corrected=true;break;}
                    }
                    if(!corrected)throw new InvalidOperationException(s.Name+": коррекция (48) не сошлась; времена не переставляются.");
                }
                converged=true;break;
            }
            if(!converged||new[]{front,tail,peak,q,h,cg}.Any(v=>!double.IsFinite(v)||v<0)||front>peak+1e-8||peak>tail+1e-8)throw new InvalidOperationException(s.Name+": формулы не дали согласованного порядка событий. Измените подтверждённые входы, не подгоняйте времена.");
            var row=new SectionResult{Name=s.Name,Distance=s.Distance,InitialDepth=s.NormalDepth,InitialDischarge=qb,MaxDepth=h,MaxLevel=s.Bed+h,WaveHeight=h-s.NormalDepth,MaxDischarge=q,DischargeAtPeak=q,
                MaxVelocity=Math.Sqrt(9.81*h/(2*(k+1))),MethodCrestVelocity=s.InitialVelocity*Math.Pow(h/s.NormalDepth,.667),MethodFloodWidth=(s.LeftWidth+s.RightWidth)*Math.Pow(h/s.NormalDepth,k),MethodFrontSpeed=cf,
                ArrivalHours=front,PeakHours=peak,LevelPeakHours=peak,RecessionHours=tail};
            if(new[]{row.MaxLevel,row.MaxVelocity,row.MethodFloodWidth!.Value,row.MethodCrestVelocity!.Value}.Any(v=>!double.IsFinite(v)))throw new InvalidOperationException(s.Name+": переполнение производных результатов.");
            var geometry=new SectionGeometry(s,Math.Max(40,h+10));var flood=geometry.Extent(row.MaxLevel-p.Zones.FloodDepth);var danger=geometry.Extent(row.MaxLevel-FloodSummary.AlgebraicDangerDepth(p.Zones,row));
            var destruction=ZoneEvaluation.DestructionReached(p.Zones,front)?geometry.Extent(row.MaxLevel-p.Zones.DestructionDepth):(Left:0d,Right:0d);
            row.FloodLeft=flood.Left;row.FloodRight=flood.Right;row.DangerLeft=danger.Left;row.DangerRight=danger.Right;row.DestructionLeft=destruction.Left;row.DestructionRight=destruction.Right;
            if(new[]{row.FloodLeft,row.FloodRight,row.DangerLeft,row.DangerRight,row.DestructionLeft,row.DestructionRight}.Any(v=>!double.IsFinite(v)||v<0))throw new InvalidOperationException(s.Name+": недопустимые геометрические ширины.");
            if(s.LeftBank.Count==0||s.RightBank.Count==0||row.MaxLevel>s.LeftBank[^1].Elevation||row.MaxLevel>s.RightBank[^1].Elevation)result.Warnings.Add(s.Name+": уровень вне диапазона горизонталей; границы используют экстраполяцию, не подтверждённую топосъёмку.");
            row.Evacuation=front<=p.EvacuationHours?"I · экстренная":front<=4?"II · до 4 часов":"III · поздняя";
            result.Sections.Add(row);front0=front;crest0=peak;tail0=tail;distance0=s.Distance;progress?.Report((index+1d)/sections.Length);
        }
        for(int i=1;i<result.Sections.Count;i++)
        {
            var a=result.Sections[i-1];var b=result.Sections[i];double dx=(b.Distance-a.Distance)/2;
            result.FloodArea+=dx*(a.FloodLeft+a.FloodRight+b.FloodLeft+b.FloodRight);result.DangerArea+=dx*(a.DangerLeft+a.DangerRight+b.DangerLeft+b.DangerRight);result.DestructionArea+=dx*(a.DestructionLeft+a.DestructionRight+b.DestructionLeft+b.DestructionRight);
        }
        if(new[]{result.FloodArea,result.DangerArea,result.DestructionArea,result.ReleasedVolume}.Any(v=>!double.IsFinite(v)))throw new InvalidOperationException("Переполнение интегральных результатов.");
        result.Warnings.Add(p.Zones.Description);result.ElapsedSeconds=watch.Elapsed.TotalSeconds;return result;
    }
    private static double DomesticDischarge(RiverSection s)=>s.NormalDepth*(s.LeftWidth+s.RightWidth)*s.InitialVelocity/((s.VolnaShape+1)*1.55);
}
