using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Validation;
using RiverGuard.Core;

namespace RiverGuard;

public partial class MainWindow
{
    private async Task VerifyVolnaComparisonAsync(string directory)
    {
        var checks=new List<string>();void Check(bool value,string name){if(!value)throw new InvalidDataException(name);checks.Add("PASS "+name);}
        var original=preferences.Copy();
        try
        {
            var p=VolnaComparisonExamples.Oreshko();string path=ProjectStorage.Create(p);SetProject(p,path);Navigation.SelectedIndex=1;UpdateLayout();await Task.Delay(150);
            Check(CalculationModeBox.Items.Count==3&&CalculationModeBox.SelectedValue?.ToString()==CalculationModes.VolnaComparison,"Volna comparison is a third distinct calculation mode");
            Check(VolnaPanel.Visibility==Visibility.Visible&&Method1997Panel.Visibility==Visibility.Collapsed&&ModelBadge.Text.Contains("ПОД ВОЛНУ"),"Volna comparison owns its settings panel and badge");
            Check(!OpeningWidthFields.IsEnabled&&!BreachFractionFields.IsEnabled&&RgComputedVolume.Visibility==Visibility.Visible,"Volna comparison excludes RG breach fields but supports explicit volume link");
            Check(SharedInputHint.Text.Contains("K/Nр")&&SharedInputHint.Text.Contains("W="),"Volna comparison explains coefficients and volume semantics");
            await RunAsync();var output=result!;
            Check(output.ModelVersion==VolnaComparisonSolver.Version&&output.VolnaComparison!=null&&output.Method1997==null&&vm.BalanceMetric=="н/п","Volna comparison result has separate identity without fabricated mass balance");
            Check(vm.Summary.Contains("не рассчитываются")&&!PlayButton.IsEnabled&&!TimeSlider.IsEnabled&&ChartTypeBox.SelectedIndex==3,"Volna comparison disables unavailable dynamic playback and defaults to event times");
            Check(p.CalculationHistory.Last().ModelVersion==VolnaComparisonSolver.Version&&ProjectStorage.Load(path).CalculationMode==CalculationModes.VolnaComparison,"Volna comparison history and schema-one project preserve new mode");
            var simple=new ApplicationPreferences{InterfaceMode="Simple",Theme="Light",ReduceMotion=true};ApplyPresentation(simple);Navigation.SelectedIndex=2;UpdateLayout();
            var columns=SectionsGrid.Columns.OfType<DataGridBoundColumn>().Where(c=>(c.Binding as Binding)?.Path.Path is nameof(RiverSection.VolnaShape) or nameof(RiverSection.VolnaConnection) or nameof(RiverSection.VolnaCoefficientSource));
            Check(columns.Count()==3&&columns.All(c=>c.Visibility==Visibility.Visible),"Volna comparison required separate coefficients remain visible in simple mode");
            Check(SectionsGrid.Columns.OfType<DataGridBoundColumn>().Where(c=>(c.Binding as Binding)?.Path.Path is nameof(RiverSection.MethodShape) or nameof(RiverSection.MethodConnection) or nameof(RiverSection.MethodCoefficientSource)).All(c=>c.Visibility==Visibility.Collapsed),"Volna comparison never silently edits coefficients of old 1997 mode");
            Screenshot(Path.Combine(directory,"volna-comparison-sections.png"));Navigation.SelectedIndex=1;UpdateLayout();await Task.Delay(100);Screenshot(Path.Combine(directory,"volna-comparison-input.png"));
            var images=ReportImages();string docx=Path.Combine(directory,"volna-comparison.docx");ExportService.Word(output,docx,images);
            using(var document=WordprocessingDocument.Open(docx,false))
            {
                Check(!new OpenXmlValidator().Validate(document).Any(),"Volna comparison DOCX validates without changing existing document structure");
                string text=document.MainDocumentPart!.Document!.InnerText;
                Check(text.Contains(VolnaComparisonSolver.Version)&&text.Contains("0,375")&&text.Contains("Mat_model")&&text.Contains("доля ширины"),"Volna comparison DOCX identifies source rule and width-fraction semantics");
                Check(text.Contains("полные расстояния от фарватера")&&text.Contains("Баланс массы, сетка и временные ряды не вычисляются"),"Volna comparison export discloses full bank widths and missing dynamic balance");
                Check(text.Contains("Восстановлен",StringComparison.OrdinalIgnoreCase)&&text.Contains("гипотеза"),"Volna comparison coefficient provenance and hypotheses survive export");
            }
            string book=Path.Combine(directory,"volna-comparison.xlsx");ExportService.Excel(output,book);
            using(var document=SpreadsheetDocument.Open(book,false))Check(!new OpenXmlValidator().Validate(document).Any(),"Volna comparison existing XLSX export remains schema-valid");
            string csv=Path.Combine(directory,"volna-comparison.csv");ExportService.Csv(output,csv);Check(File.ReadAllText(csv).Contains("Mat_model")&&File.ReadAllText(csv).Contains("гипотеза"),"Volna comparison CSV preserves source and coefficient provenance");
            p.VolnaComparison.ReferenceSourceDischarge=297.15;p.VolnaComparison.SourceProvenance="Ot_GU Орешко Волга, Q0, conditional UI test";await RunAsync();
            Check(result!.VolnaComparison!.SourcePeakDischarge==297.15&&vm.Warnings.Any(w=>w.Contains("НЕ пересчитывается")),"Volna comparison UI identifies externally supplied Q0");
            output=result;bool failed=false;p.VolnaComparison.ReferenceSourceDischarge=1e308;
            try{await RunAsync();}catch(ArgumentException){failed=true;}
            Check(failed&&ReferenceEquals(result,output)&&p.CalculationHistory.Last().Status=="Ошибка"&&p.CalculationHistory.Last().ModelVersion==VolnaComparisonSolver.Version,"Volna comparison arithmetic failure preserves previous results and records correct model");
            p.VolnaComparison.ReferenceSourceDischarge=null;p.VolnaComparison.SourceProvenance="";p.VolnaComparison.WidthFraction=0;await RunAsync();
            Check(result!.VolnaComparison!.NoAccident&&vm.Summary.Contains("не определено")&&result.Sections.All(s=>s.ArrivalHours==null)&&vm.BalanceMetric=="н/п","Volna comparison closed source displays undefined events not zero balance or fabricated wave");
            string closedDoc=Path.Combine(directory,"volna-closed.docx");ExportService.Word(result,closedDoc,ReportImages());
            using(var document=WordprocessingDocument.Open(closedDoc,false))Check(document.MainDocumentPart!.Document!.InnerText.Contains("Tг · приход гребня, чне определено"),"Volna comparison closed-source DOCX never reports a fictitious zero crest time");
            var restored=ProjectStorage.Load(path);Check(restored.SchemaVersion==1&&restored.VolnaComparison.WidthFraction==0&&restored.Sections[0].VolnaCoefficientSource.Contains("гипотеза"),"Volna comparison settings coefficients and history survive storage round trip");
            restored.CalculationMode=CalculationModes.Rg1D;SetProject(restored);Check(VolnaPanel.Visibility==Visibility.Collapsed&&restored.VolnaComparison.WidthFraction==0,"Returning to RG1D retains inactive comparison settings");
        }
        finally{ApplyPresentation(original);}
        File.WriteAllLines(Path.Combine(directory,"volna-comparison-checks.txt"),checks);
    }
}
