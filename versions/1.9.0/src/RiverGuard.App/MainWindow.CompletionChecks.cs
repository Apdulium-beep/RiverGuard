using System.IO;
using System.Text;
using System.Xml.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Validation;
using RiverGuard.Core;
using RiverGuard.Controls;
using W=DocumentFormat.OpenXml.Wordprocessing;

namespace RiverGuard;
public partial class MainWindow
{
    private async Task VerifyCompletionAsync(string directory)
    {
        var checks=new List<string>();void Check(bool value,string name){if(!value)throw new InvalidDataException(name);checks.Add("PASS "+name);}
        var appearance=presentation.Copy();
        try
        {
            var stable=presentation.Copy();stable.ReduceMotion=true;ApplyPresentation(stable);
            var p=VolnaComparisonExamples.Oreshko();p.Isodates.LeftDepthStep=.5;p.Isodates.RightDepthStep=.7;SetProject(p);await RunAsync();Navigation.SelectedIndex=3;UpdateLayout();
            Check(ChartTypeBox.Items.Count==14 && EstimateShapeButton.Visibility==Visibility.Visible,"Completion longitudinal Q H V Z evacuation charts are available");
            foreach(int mode in new[]{3,4,7,8,9,10,11,12,13})
            {
                ChartTypeBox.SelectedIndex=mode;UpdateAnalysis();Check(AnalysisChart.Lines.Any(l=>l.Points.Count==3),"Completion chart has real section values mode "+mode);
                var svg=AnalysisChart.Svg();var xml=XDocument.Parse(Encoding.UTF8.GetString(svg));XNamespace ns="http://www.w3.org/2000/svg";
                Check(xml.Root?.Name==ns+"svg"&&xml.Descendants(ns+"polyline").Any()&&!xml.Descendants(ns+"image").Any(),"Completion SVG uses vector paths without raster images mode "+mode);
                File.WriteAllBytes(Path.Combine(directory,"completed-chart-"+mode+".svg"),svg);
            }
            ChartTypeBox.SelectedIndex=3;DistanceAxisBox.SelectedIndex=1;UpdateAnalysis();Check(AnalysisChart.XCategories.Count==3&&AnalysisChart.Lines.First().Points.Select(v=>v.X).SequenceEqual(new[]{1d,2,3}),"Completion numbered section axis preserves all point positions");
            Check(AnalysisChart.HoverValues(2).Count==3&&AnalysisChart.HoverValues(2).All(v=>v.Contains("Створ 2")),"Completion hover shows all lines and selected station identity");
            Check(ResultProfile.Lines.Count==4&&ResultProfile.Lines.All(v=>v.Name.Contains("м"))&&ResultProfile.YTitle.Contains("БСВ")&&ResultProfile.XTitle.Contains("фарватер"),"Completion morphology displays four named numeric levels and required axes");
            Check(ChartView.NiceStep(33)==10&&ChartView.NiceStep(.035)==.01&&ChartView.AxisNumber(10)=="10","Completion axes use 1 2 5 steps without three redundant decimal zeroes");
            var crowded=new ChartView{XTitle="Ось <безопасная>",YTitle="м"};for(int i=0;i<20;i++)crowded.Lines.Add(new(){Name="Длинная легенда "+i+" <script>",Color=Colors.Teal,Points=new(){new(0,i),new(1,i+1)}});
            string safe=Encoding.UTF8.GetString(crowded.Svg(800,400));Check(safe.Contains("&lt;script&gt;")&&!safe.Contains("<script>")&&crowded.HoverValues(.5).Count==20,"Completion SVG escapes label text and retains every legend and hover line");
            var broad=VolnaComparisonExamples.Oreshko();var large=new Solver().Run(broad);large.Sections=Enumerable.Range(1,23).Select(i=>new SectionResult{Name="Створ "+i,Distance=i*5000,InitialDepth=large.Sections[0].InitialDepth,MaxDepth=large.Sections[0].MaxDepth,MaxLevel=large.Sections[0].MaxLevel,MaxVelocity=large.Sections[0].MaxVelocity,MaxDischarge=large.Sections[0].MaxDischarge,ArrivalHours=i*.3,PeakHours=i*.4,RecessionHours=30+i}).ToList();var template=broad.Sections[0];large.Source.Sections=new(large.Sections.Select(row=>new RiverSection{Name=row.Name,Distance=row.Distance,Bed=template.Bed,NormalDepth=template.NormalDepth,LeftWidth=template.LeftWidth,RightWidth=template.RightWidth,InitialVelocity=.5}));
            foreach(int mode in new[]{7,8,9,10,12,13})
                Check(Longitudinal(large,mode,true).Lines.Single().Points.Count==23,"23 section profile "+mode);
            var pages=ZonePlanView.Pages(large);Check(pages.Count==4&&pages.All(v=>v.Name.Contains("разрыв")),"Completion 23-section schematic is split into four overlapping scale-break panels");
            for(int i=0;i<pages.Count;i++)File.WriteAllBytes(Path.Combine(directory,"completed-plan-"+i+".png"),pages[i].Png);
            Navigation.SelectedIndex=4;IsoSectionBox.SelectedIndex=1;IsoFilter_Changed(this,new SelectionChangedEventArgs(ComboBox.SelectionChangedEvent,Array.Empty<object>(),Array.Empty<object>()));Check(vm.FilteredIsolines.Any(v=>v.Kind=="Скорость")&&vm.FilteredDrying.Count>0&&IsoDurationBox.IsEnabled,"Completion bank page exposes velocity contours drying grid and actual-duration editor");
            IsoDurationBox.Text="50";IsoDurationBox.GetBindingExpression(TextBox.TextProperty)!.UpdateSource();Check(p.Sections[0].ActualDryingHours==50,"Completion actual duration editor writes the selected section only");await RunAsync();Check(Math.Abs(result!.DryingContours.First(v=>v.Section==p.Sections[0].Name&&v.IsBoundary&&v.CalculatedHours>0).ActualHours-50)<1e-8,"Completion recomputation applies edited actual duration");
            var other=CalculationRecord.Create(Examples.ThreeSections(),new Solver().Run(Examples.ThreeSections()));var images=ReportImages();string word=Path.Combine(directory,"completed-report.docx");ExportService.Word(result,word,images,other);
            using(var document=WordprocessingDocument.Open(word,false))
            {
                var validation=new OpenXmlValidator().Validate(document).ToList();Check(validation.Count==0,"Completion mixed-orientation report OpenXML valid: "+string.Join("; ",validation.Select(v=>v.Description)));
                var body=document.MainDocumentPart!.Document!.Body!;string text=body.InnerText;
                Check(text.IndexOf("1. Итог")<text.IndexOf("3. Сводные")&&text.IndexOf("3. Сводные")<text.IndexOf("Приложение А"),"Completion textual conclusion precedes one summary and appendices");
                Check(text.Contains("ΔT, ч") && text.Contains("B = Bл + Bп"),"Word reports duration and total width");
                Check(body.Descendants<W.Table>().Count(t=>t.Elements<W.TableRow>().First().Elements<W.TableCell>().Count()==15)==1&&body.Descendants<W.PageSize>().Any(v=>v.Orient?.Value==W.PageOrientationValues.Landscape),"Completion one wide result table uses landscape pages");
                Check(text.Contains("км²")&&text.Contains("левый берег")&&text.Contains("Сопоставление с другим режимом")&&text.Contains(other.ModelVersion),"Completion report has bank areas evacuation and actual cross-model history comparison");
                Check(text.Contains("Приложение Б")&&text.Contains("Фактическое время")&&text.Contains("0,500")&&text.Contains("0,700"),"Completion contour settings and drying times survive DOCX export");
                Check(body.Elements<W.Paragraph>().Where(v=>v.InnerText.StartsWith("Рисунок ")).Count()==images.Count,"Completion figure numbering matches compact chart set");
            }
            var excerpt=SectionExcerpt(result,result.Sections[0].Name);string sectionPath=Path.Combine(directory,"completed-section.docx");ExportService.Word(excerpt,sectionPath,new());
            using(var sectionDocument=WordprocessingDocument.Open(sectionPath,false)){Check(!new OpenXmlValidator().Validate(sectionDocument).Any()&&excerpt.Sections.Count==1&&excerpt.Source.Sections.Count==1&&result.Sections.Count==3,"Completion single-station excerpt is valid and leaves source run unchanged");Check(sectionDocument.MainDocumentPart!.Document!.InnerText.Contains("По одному створу площадь")&&excerpt.Isolines.All(v=>v.Section==excerpt.Sections[0].Name),"Completion excerpt excludes other stations and does not invent integrated area");}
            byte[] invariant=AnalysisChart.Svg();ApplyPresentation(new(){Theme="Light",InterfaceMode="Standard"});Check(invariant.SequenceEqual(AnalysisChart.Svg()),"Completion vector export is invariant to presentation theme");Navigation.SelectedIndex=3;ChartTypeBox.SelectedIndex=11;UpdateLayout();await Task.Delay(100);Screenshot(Path.Combine(directory,"completed-analysis.png"));Navigation.SelectedIndex=4;UpdateLayout();BindIsoDuration();await Task.Delay(100);UpdateLayout();Check(Descendants<DataGrid>(IsoPage).Where(g=>g.IsVisible).All(g=>g.Columns.All(c=>c.ActualWidth>=120)),"Completion visible isodate columns remain readable after tab layout");Screenshot(Path.Combine(directory,"completed-isodates.png"));
        }
        finally{ApplyPresentation(appearance);DistanceAxisBox.SelectedIndex=0;}
        File.WriteAllLines(Path.Combine(directory,"completion-checks.txt"),checks);
    }
}
