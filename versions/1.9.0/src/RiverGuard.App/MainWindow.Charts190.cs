using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using RiverGuard.Core;
using RiverGuard.Controls;

namespace RiverGuard;
public partial class MainWindow
{
    private static ChartView Longitudinal(SimulationResult output,int mode,bool numbered=false)
    {
        var chart=new ChartView{XTitle=numbered?"Номер створа (в скобках — км)":"Расстояние от гидроузла, км",EmptyMessage="Для этой величины нет определённых результатов"};var rows=output.Sections.OrderBy(s=>s.Distance).ToArray();
        double X(SectionResult row)=>numbered?Array.IndexOf(rows,row)+1:row.Distance/1000;
        foreach(var row in rows){chart.PointLabels[X(row)]=row.Name+" · "+(row.Distance/1000).ToString("F3")+" км";if(numbered)chart.XCategories[X(row)]=$"{Array.IndexOf(rows,row)+1} ({row.Distance/1000:0.###})";}
        void Add(string name,Func<SectionResult,double?> value,System.Windows.Media.Color color,bool dash=false)=>chart.Lines.Add(new(){Name=name,Color=color,Dashed=dash,Points=rows.Where(s=>value(s).HasValue).Select(s=>new Sample(X(s),value(s)!.Value)).ToList()});
        switch(mode)
        {
            case 3:chart.YTitle="Время, ч";Add("Фронт Tф",s=>s.ArrivalHours,Teal);Add("Гребень Tг",s=>s.WavePeakHours,Red);Add("Хвост / спад Tх",s=>s.RecessionHours,Purple);break;
            case 4:
                chart.YTitle="Полные границы от фарватера, м";
                foreach(var (zone,name,color) in new[]{(0,"ВЗМ",Teal),(1,"ВКЗМ",Red),(2,"КР",Amber)}){var extents=rows.ToDictionary(s=>s,s=>FloodSummary.Extent(output,s,zone));Add(name+" · левый",s=>extents[s].Left,color);Add(name+" · правый",s=>-extents[s].Right,color,true);}break;
            case 7:chart.YTitle="Максимальный расход Q, м³/с";Add("Qmax",s=>s.MaxDischarge,Blue);break;
            case 8:chart.YTitle="Максимальная глубина H, м";Add("Hmax",s=>s.MaxDepth,Teal);break;
            case 9:chart.YTitle="Максимальная скорость V, м/с";Add("Vmax",s=>s.MaxVelocity,Purple);break;
            case 10:chart.YTitle="Максимальная отметка Z, м";Add("Zmax",s=>s.MaxLevel,Amber);break;
            case 12:
                chart.YTitle="Длительность затопления, ч";
                Add("Tх − Tф",s=>s.FloodDurationHours,Teal);
                break;
            case 13:
                chart.YTitle="Полная ширина ВЗМ, м";
                var widths=rows.ToDictionary(s=>s,s=>FloodSummary.Extent(output,s,0));
                Add("Bл + Bп",s=>widths[s].Left+widths[s].Right,Blue);
                break;
            case 11:
                chart.YTitle="Время прихода фронта, ч";Add("Tф · фронт",s=>s.ArrivalHours,Blue);
                if(rows.Length>0)foreach(var (hours,name,color) in new[]{(output.Source.EvacuationHours,"I / II",Red),(4d,"II / III",Amber)})chart.Lines.Add(new(){Name=name+" · "+hours.ToString("F3")+" ч",Color=color,Dashed=true,Points=new(){new(X(rows[0]),hours),new(X(rows[^1]),hours)}});
                foreach(var interval in FloodSummary.Evacuation(output))
                {
                    if(interval.ToKm>=rows.Last().Distance/1000-1e-9||interval.Zone=="не определено")continue;
                    double location=interval.ToKm;if(numbered){int i=0;while(i<rows.Length-1&&rows[i+1].Distance/1000<location)i++;location=i+1+(location-rows[i].Distance/1000)/Math.Max(1e-12,(rows[Math.Min(i+1,rows.Length-1)].Distance-rows[i].Distance)/1000);}
                    chart.Lines.Add(new(){Name=$"Граница: {interval.ToKm:F3} км",Color=Purple,Dashed=true,Points=new(){new(location,0),new(location,4)}});
                }break;
        }
        return chart;
    }
    private static void CopyChart(ChartView from,ChartView to)
    {
        to.Lines.Clear();to.Lines.AddRange(from.Lines);to.XCategories.Clear();to.PointLabels.Clear();foreach(var pair in from.XCategories)to.XCategories.Add(pair.Key,pair.Value);foreach(var pair in from.PointLabels)to.PointLabels.Add(pair.Key,pair.Value);to.XTitle=from.XTitle;to.YTitle=from.YTitle;to.EmptyMessage=from.EmptyMessage;to.MarkerX=null;to.Refresh();
    }
    private void SaveSvg_Click(object sender,RoutedEventArgs e)
    {
        if(!NeedResult())return;if(ChartTypeBox.SelectedIndex==6){Notify("SVG доступен для графиков. Для схемы выберите PNG; она сохраняется с явным разрывом продольного масштаба.");return;}
        var path=Output("Векторный рисунок SVG|*.svg","_график");if(path!=null)ExportAction(()=>File.WriteAllBytes(path,AnalysisChart.Svg()),path);
    }
    private CalculationRecord? OtherRun()=>vm.Project.CalculationHistory.LastOrDefault(v=>v.Status=="Выполнен"&&v.ModelVersion!=result?.ModelVersion&&v.Sections.Count>0);
    private static SimulationResult SectionExcerpt(SimulationResult output,string name)
    {
        var copy=JsonSerializer.Deserialize<SimulationResult>(JsonSerializer.Serialize(output,ProjectData.Json),ProjectData.Json)!;copy.Sections=copy.Sections.Where(v=>v.Name==name).ToList();copy.Source.Sections=new(copy.Source.Sections.Where(v=>v.Name==name));copy.Isolines=copy.Isolines.Where(v=>v.Section==name).ToList();copy.DryingContours=copy.DryingContours.Where(v=>v.Section==name).ToList();copy.Source.Name+=" · "+name;copy.Warnings.Add("Выдержка по одному створу из ранее выполненного расчёта, не новый независимый расчёт. Площадь и продольные зоны по одному створу не определяются.");return copy;
    }
    private void SectionReport_Click(object sender,RoutedEventArgs e)
    {
        if(!NeedResult()||ResultSectionBox.SelectedItem is not SectionResult selected)return;
        var copy=SectionExcerpt(result!,selected.Name);
        var input=copy.Source.Sections[0];var chart=new ChartView();DrawProfile(chart,new SectionGeometry(input),input.Bed+selected.InitialDepth,selected.MaxLevel,null,copy.Source.ReservoirLevel);
        var path=Output("Отчёт по створу DOCX|*.docx","_"+SafeName(selected.Name));if(path!=null)ExportAction(()=>ExportService.Word(copy,path,new(){("Морфоствор · "+selected.Name,chart.Png(1200,600,1.6))}),path);
    }
    private void BindIsoDuration()
    {
        foreach(var grid in Descendants<DataGrid>(IsoPage)){grid.MinColumnWidth=120;foreach(var column in grid.Columns)column.MinWidth=120;}
        if(IsoDurationBox==null||result==null)return;string? name=IsoSectionBox.SelectedItem as string;var input=vm.Project.Sections.FirstOrDefault(s=>s.Name==name);IsoDurationBox.DataContext=input;IsoDurationBox.IsEnabled=input!=null;
        IsoDurationBox.SetBinding(TextBox.TextProperty,new Binding(nameof(RiverSection.ActualDryingHours)){Mode=BindingMode.TwoWay,Converter=new OptionalNumberConverter(),ValidatesOnExceptions=true});
        var row=result.Sections.FirstOrDefault(s=>s.Name==name);IsoDurationHint.Text=row==null?"Выберите отдельный створ. Пусто — расчётная длительность; после изменения F5.":$"Расчётная: {(row.DrainageHours.HasValue?row.DrainageHours.Value.ToString("F3"):"не определено")} ч. Пусто — расчётная; после изменения F5.";
    }
}
