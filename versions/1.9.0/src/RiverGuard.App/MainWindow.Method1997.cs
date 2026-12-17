using System.Windows;
using System.Windows.Controls;
using RiverGuard.Core;
using RiverGuard.Controls;

namespace RiverGuard;

public partial class MainWindow
{
    private void MethodMode_Changed(object sender,SelectionChangedEventArgs e)
    {
        if(Method1997Panel==null)return;
        AdaptScenario();UpdateMethodPresentation();
        Dispatcher.InvokeAsync(()=>{AdaptScenario();UpdateMethodPresentation();ApplyPresentation(presentation);});
    }
    private void UpdateMethodPresentation()
    {
        if(Method1997Panel==null)return;
        bool comparison=vm.Project.CalculationMode==CalculationModes.VolnaComparison;
        bool method=CalculationModes.IsAlgebraic(vm.Project.CalculationMode);
        if(EstimateShapeButton!=null)EstimateShapeButton.Visibility=method?Visibility.Visible:Visibility.Collapsed;
        Method1997Panel.Visibility=method&&!comparison?Visibility.Visible:Visibility.Collapsed;
        if(VolnaPanel!=null)VolnaPanel.Visibility=comparison?Visibility.Visible:Visibility.Collapsed;
        if(RgStorageHint!=null)RgStorageHint.Visibility=RgComputedVolume.Visibility=method&&!comparison?Visibility.Collapsed:Visibility.Visible;
        if(ModelBadge!=null)ModelBadge.Text=comparison?"ПОД ВОЛНУ / EXPERIMENTAL":method?"МЕТОДИКА 1997 / EXPERIMENTAL":"RG-1D / 1.3";
        OpeningWidthFields.IsEnabled=BreachFractionFields.IsEnabled=!method;
        if(ChartTypeBox!=null)foreach(int index in new[]{0,1,2,5})((ComboBoxItem)ChartTypeBox.Items[index]).Visibility=method?Visibility.Collapsed:Visibility.Visible;
        if(ScenarioPageTitle!=null&&method){ScenarioPageTitle.Text="Методика ВНИИ ГОЧС · 1997";ScenarioPageHint.Text="Отдельная экспериментальная транскрипция. Мгновенный прорыв, явные коэффициенты; источники и интерпретации открыты.";}
        if(SharedInputHint!=null)SharedInputHint.Text=method?"В этом режиме общий объём и площадь относятся к НПУ, уровень — к моменту аварии. Дно нулевого створа = дно у плотины. Ниже задайте мгновенное разрушение (0 мин), отключите долю длины плотины. Cd, ширина прорана RG-1D, сетка, горизонт времени и порог прихода не используются. K и Nр вводятся в таблице створов с обоснованием.":"RG-1D: численная модель; новые методические коэффициенты в этом режиме не участвуют.";
        if(comparison&&ScenarioPageTitle!=null&&ScenarioPageHint!=null&&SharedInputHint!=null){ScenarioPageTitle.Text="Под Волну · отдельная модель";ScenarioPageHint.Text="Сопоставление по доступным формулам, без обещания совпадения и без эмпирической подгонки.";SharedInputHint.Text="W — объём при аварии; опорный уровень ниже позволяет явно включить W=Wоп+S·(Z−Zоп). Hв нужен для Nв=Hв·Sв/Wв. При независимом W проверяйте согласованность данных. Мгновенный прорыв (0 мин); сетка, горизонт времени, Cd и ширина RG-1D не используются. K/Nр — отдельные колонки «Под Волну».";}
    }
    private void EstimateShape_Click(object sender, RoutedEventArgs e)
    {
        if (!Commit() || !CalculationModes.IsAlgebraic(vm.Project.CalculationMode)) return;
        if (vm.SelectedSection is not { } section) { Notify("Выберите створ."); return; }
        ValleyShapeEstimate fit;
        try { fit = ValleyShapeEstimate.Fit(section); }
        catch (ArgumentException ex) { Notify(ex.Message); return; }

        bool comparison = vm.Project.CalculationMode == CalculationModes.VolnaComparison;
        double previous = comparison ? section.VolnaShape : section.MethodShape;
        string source = comparison ? section.VolnaCoefficientSource : section.MethodCoefficientSource;
        const string prefix = "Оценка RiverGuard по берегам";
        const string separator = "\nИсходное обоснование до оценки K: ";
        if (source.StartsWith(prefix) && source.Contains(separator))
            source = source.Split(separator, 2)[1];
        string note = $"{prefix}: K={fit.K:F3}, уровней {fit.Levels}, H до {fit.MaxDepth:F3} м, макс. ошибка ширины {fit.MaxErrorPercent:F3} %.";
        string prompt = $"{section.Name} · {vm.Project.CalculationMode}\n{note}\n" +
            "МНК для ln(B/Bб) = K·ln(H/Hб). Это оценка по введённым точкам, алгоритм «Волны» неизвестен. " +
            "После правки профиля повторите оценку.\n" +
            $"Заменить K={previous:F3}? Nр останется прежним. Проверьте его обоснование.";
        if (MessageBox.Show(this, prompt, "Форма долины", MessageBoxButton.YesNo,
            MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        if (comparison) section.VolnaShape = fit.K;
        else section.MethodShape = fit.K;
        // A fit supplies no evidence for Nр. Keep the required field empty if it was missing.
        if (!string.IsNullOrWhiteSpace(source))
        {
            if (comparison) section.VolnaCoefficientSource = note + separator + source;
            else section.MethodCoefficientSource = note + separator + source;
        }
        Status.Text = $"{section.Name} · K={fit.K:F3}. Проверьте источник K и Nр, затем нажмите F5.";
    }

    private void Sources_Click(object sender,RoutedEventArgs e)
    {
        var window=new Window{Title="RiverGuard · Источники",Owner=this,Width=1000,Height=760,MinWidth=700,MinHeight=500,WindowStartupLocation=WindowStartupLocation.CenterOwner,
            Background=Background,Foreground=Foreground,FontFamily=FontFamily,Content=new SourcesView{Margin=new Thickness(28)}};
        window.ShowDialog();
    }
    private void MethodExample_Click(object sender,RoutedEventArgs e)
    {
        if(ConfirmReplace()){SetProject(Method1997Examples.Control());Notify("Загружен синтетический контроль формул с K=Nр=1. Это не эталон результата «Волны»; значения коэффициентов демонстрационные.");}
    }
    private void VolnaExample_Click(object sender,RoutedEventArgs e)
    {
        if(ConfirmReplace()){SetProject(VolnaComparisonExamples.Oreshko());Notify("Диагностический пример «Орешко». K восстановлен из H/V эталона и не является независимой проверкой скорости; Nр=1 — гипотеза. Q₀ по водосливу, не подставлен из «Волны». Прочитайте ограничения в параметрах и результате.");}
    }
}
