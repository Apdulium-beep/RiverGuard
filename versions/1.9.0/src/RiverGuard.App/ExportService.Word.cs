using System.IO;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using RiverGuard.Core;
using RiverGuard.Controls;
using W=DocumentFormat.OpenXml.Wordprocessing;
using A=DocumentFormat.OpenXml.Drawing;
using DW=DocumentFormat.OpenXml.Drawing.Wordprocessing;
using PIC=DocumentFormat.OpenXml.Drawing.Pictures;

namespace RiverGuard;
public static partial class ExportService
{
    public static void Word(SimulationResult r,string path,List<(string Name,byte[] Png)> images,CalculationRecord? comparison=null)
    {
        using var report=new WordReport(path);var p=r.Source;
        report.Text("РАСЧЁТ ВОЛНЫ ПРОРЫВА",true);report.Text(p.Name,true);
        report.Text("Исполнитель: "+(string.IsNullOrWhiteSpace(p.Executor)?"не указан":p.Executor));
        report.Text($"Гидроузел N: {p.HydroUnitNumber}. {r.Created:dd.MM.yyyy HH:mm:ss}. RiverGuard {(string.IsNullOrWhiteSpace(r.ApplicationVersion)?Updates.UpdateService.CurrentVersionText:r.ApplicationVersion)}. Модель: {r.ModelVersion}.");
        report.Text("Исследовательский расчёт, не аттестован; метод и ограничения — раздел 8.");
        report.Text("1. Итог расчёта",true);report.Text(FloodSummary.Narrative(r));
        report.Text("2. Исходные данные по гидроузлу",true);
        report.Table(new[]{"Обозначение / параметр","Значение"},new[]{
            new[]{"Wв · заданный / опорный объём, млн м³",F(p.ReservoirVolume)},new[]{"Hв · опорная глубина, м",F(p.CalculationMode==CalculationModes.Method1997?p.Method1997.ReferenceDepth:p.CalculationMode==CalculationModes.VolnaComparison?p.VolnaComparison.ReferenceDepth:(p.ReservoirReferenceLevel??p.ReservoirLevel)-p.DamBed)},
            new[]{"Sв · площадь, км²",F(p.ReservoirArea)},new[]{"Bв · ширина водохранилища / длина плотины RG-1D, м",F(p.CalculationMode==CalculationModes.Method1997?p.Method1997.ReservoirWidth:p.CalculationMode==CalculationModes.VolnaComparison?p.VolnaComparison.ReservoirWidth:p.DamLength)},
            new[]{"Hбо / Bбо / Vбо, м / м / м·с⁻¹",F(p.LowerDepth)+" / "+F(p.LowerWidth)+" / "+F(p.LowerVelocity)},new[]{"Hр · глубина при аварии, м",F(p.ReservoirDepth)},new[]{"Eр · смысл зависит от режима",p.CalculationMode==CalculationModes.VolnaComparison?F(p.VolnaComparison.WidthFraction)+" · доля ширины":p.CalculationMode==CalculationModes.Method1997?F(p.Method1997.AreaFraction)+" · доля площади":p.UseDestructionFraction?F(p.DestructionFraction)+" · доля длины":"ширина задана напрямую"},new[]{"P · порог над дном, м",F(p.SillElevation-p.DamBed)}});
        report.Text("Полные параметры, коэффициенты и исходные профили сохранены в приложении А.");
        report.EndSection(false);report.Text("3. Сводные результаты по створам",true);
        report.Text("Q, V и H — максимумы соответствующего режима; они могут наступать не одновременно. Времена RG-1D относятся к превышению фона, алгебраических режимов — к методическим событиям. «Не определено» не означает ноль.");
        report.Table(new[]{"Створ","L, км","Q, м³/с","Tф, ч","Tг, ч","Tх, ч","ΔT, ч","H, м","Hг, м","V, м/с","Z, м","Bл, м","Bп, м","B, м","Vосуш, м/ч"},r.Sections.OrderBy(s=>s.Distance).Select(s=>{var edge=FloodSummary.Extent(r,s,0);return new[]{s.Name,F(s.Distance/1000),F(s.MaxDischarge),F(s.ArrivalHours),F(s.WavePeakHours),F(s.RecessionHours),F(s.FloodDurationHours),F(s.MaxDepth),F(s.WaveHeight),F(s.MaxVelocity),F(s.MaxLevel),F(edge.Left),F(edge.Right),F(edge.Left+edge.Right),F(s.DryingRate)};}),true);
        report.Text("ΔT = Tх − Tф — длительность затопления. B = Bл + Bп — ширина ВЗМ по профилю, включая русло. Средняя скорость спада / Vосуш: в алгебраических режимах Hг/(Tх−Tг); в RG-1D — диагностическая скорость из рассчитанной истории с заданным коэффициентом осушения. Изодаты — приложение Б.");
        if(comparison!=null)
        {
            report.Text("Сопоставление с другим режимом из истории",true);report.Text($"Сравниваемый запуск: {comparison.Created:dd.MM.yyyy HH:mm:ss}, {comparison.ModelVersion}. Это сравнение запусков, НЕ доказательство эквивалентности. Входы могут различаться; параметры второго запуска приведены в приложении В.");
            report.Table(new[]{"Створ","Q текущий","Q другой","H текущая","H другая","V текущая","V другая","Tг текущий","Tг другой"},r.Sections.Select(s=>{var other=comparison.Sections.FirstOrDefault(v=>v.Name==s.Name&&Math.Abs(v.Distance-s.Distance)<1e-6);return new[]{s.Name,F(s.MaxDischarge),F(other?.MaxDischarge),F(s.MaxDepth),F(other?.MaxDepth),F(s.MaxVelocity),F(other?.MaxVelocity),F(s.WavePeakHours),F(other?.PeakHours)};}),true);
        }
        else report.Text("Сопоставление режимов: второго рассчитанного запуска из истории нет. Результаты не подставлены и не выдуманы.");
        report.EndSection(true);report.Text("4. Зоны и эвакуация",true);report.Text(p.Zones.Description);
        report.Table(new[]{"Зона","От, км","До, км"},FloodSummary.Evacuation(r).Select(v=>new[]{v.Zone,F(v.FromKm),F(v.ToKm)}));
        report.Text("5. Графические результаты",true);var figures=WithPlan(r,images);
        if(figures.Count>0)report.Text($"Графики и схемы приведены на рисунках 1–{figures.Count}. Для схем с разрывом масштаба реальные расстояния подписаны у створов.");
        foreach(var image in figures)report.Image(image.Name,image.Png);
        report.Text("6. Изодаты по берегам — приложение Б",true);report.Text("Приведены отдельные линии глубины и скорости, их шаги по берегам и временные контуры осушения. Отсутствующие временные данные не заменяются нулями.");
        report.Text("7. Баланс и диагностика",true);report.Text(ReportDiagnostics(r));
        report.Text("8. Метод и ограничения",true);report.Text(MethodFor(p));foreach(string warning in r.Warnings)report.Text("• "+warning);
        report.Text("9. Источники и проверяемость",true);foreach(var source in SourceCatalog.Entries){report.Text(source.Title,true);report.Text(source.Citation);report.Text("Применение: "+source.Application);report.Text("Ограничения: "+source.Limitations);if(source.Url.Length>0)report.Text(source.Url);}
        report.Text("SHA256 исследованного скана: "+SourceCatalog.ScanSha256+". PDF не распространяется с приложением.");report.Text("Автор приложения RiverGuard: Apdulium-beep.");
        report.Text("Приложение А. Параметры и подробности створов",true);report.Table(new[]{"Параметр","Значение"},Parameters(p));report.Text(p.Notes);
        foreach(var s in r.Sections)
        {
            var input=p.Sections.Single(v=>v.Name==s.Name);report.Text(s.Name,true);
            report.Table(new[]{"Показатель","Значение"},new[]{new[]{"Удаление L, км",F(s.Distance/1000)},new[]{"Бытовая глубина / скорость, м / м·с⁻¹",F(input.NormalDepth)+" / "+F(input.InitialVelocity)},new[]{"Дно, м",F(input.Bed)},new[]{"Фактическая продолжительность осушения, ч",F(input.ActualDryingHours??s.DrainageHours)},new[]{"Tг · приход гребня, ч",F(s.WavePeakHours)},new[]{"Ширина B, формула (51), м",F(s.MethodFloodWidth)},new[]{"Поверхностная Vг (52), м/с",F(s.MethodCrestVelocity)}});
            report.Table(new[]{"Берег","От фарватера, м","Отметка, м"},input.LeftBank.Select(v=>new[]{"Левый",F(v.Distance),F(v.Elevation)}).Concat(input.RightBank.Select(v=>new[]{"Правый",F(v.Distance),F(v.Elevation)})));
        }
        report.Text("Приложение Б. Изодаты и осушение",true);
        foreach(var s in r.Sections)
        {
            report.Text(s.Name,true);report.Table(new[]{"Тип","Берег","h, м","R, м","V, м/с","Осушение, ч"},r.Isolines.Where(v=>v.Section==s.Name).Select(v=>new[]{v.Kind,v.Bank,F(v.Depth),F(v.Distance),F(v.Velocity),F(v.DryingHours)}));
            report.Table(new[]{"Берег","Расчётное время, ч","Фактическое время, ч","R края, м","Точка"},r.DryingContours.Where(v=>v.Section==s.Name).Select(v=>new[]{v.Bank,F(v.CalculatedHours),F(v.ActualHours),F(v.Distance),v.IsBoundary?"начало / конец":"шаг времени"}));
        }
        if(comparison!=null){report.Text("Приложение В. Исходные данные сравниваемого запуска",true);report.Table(new[]{"Параметр","Значение"},Parameters(comparison.Input));report.Text(comparison.Input.Notes);}
        report.Finish();
    }
    private sealed class WordReport : IDisposable
    {
        private readonly WordprocessingDocument document;private readonly MainDocumentPart main;private readonly W.Body body;private uint imageId=1;
        internal WordReport(string path)
        {
            document=WordprocessingDocument.Create(path,WordprocessingDocumentType.Document);main=document.AddMainDocumentPart();main.Document=new W.Document();body=main.Document.AppendChild(new W.Body());
            var styles=main.AddNewPart<StyleDefinitionsPart>();styles.Styles=new W.Styles(new W.DocDefaults(new W.RunPropertiesDefault(new W.RunPropertiesBaseStyle(new W.RunFonts{Ascii="Calibri",HighAnsi="Calibri"},new W.FontSize{Val="22"}))));
        }
        internal void Text(string value,bool heading=false)
        {
            foreach(string line in value.Split('\n')){var properties=new W.RunProperties(new W.FontSize{Val=heading?"27":"22"});if(heading)properties.PrependChild(new W.Bold());var pp=new W.ParagraphProperties(new W.SpacingBetweenLines{After=heading?"160":"100"});if(heading||line.StartsWith("Рисунок "))pp.PrependChild(new W.KeepNext());body.Append(new W.Paragraph(pp,new W.Run(properties,new W.Text(line){Space=SpaceProcessingModeValues.Preserve})));}
        }
        internal void Table(string[] headers,IEnumerable<string[]> data,bool wide=false)
        {
            int total=wide?15398:10466,width=total/headers.Length;
            var table=new W.Table(new W.TableProperties(new W.TableWidth{Type=W.TableWidthUnitValues.Dxa,Width=total.ToString()},new W.TableBorders(new W.TopBorder{Val=W.BorderValues.Single,Size=4},new W.BottomBorder{Val=W.BorderValues.Single,Size=4},new W.InsideHorizontalBorder{Val=W.BorderValues.Single,Size=4},new W.InsideVerticalBorder{Val=W.BorderValues.Single,Size=4}),new W.TableLayout{Type=W.TableLayoutValues.Fixed}));table.Append(new W.TableGrid(headers.Select(_=>new W.GridColumn{Width=width.ToString()})));
            foreach(var (values,index) in new[]{headers}.Concat(data).Select((v,i)=>(v,i)))
            {
                var row=new W.TableRow();if(index==0)row.Append(new W.TableRowProperties(new W.TableHeader()));
                for(int i=0;i<headers.Length;i++){var cp=new W.TableCellProperties(new W.TableCellWidth{Width=width.ToString(),Type=W.TableWidthUnitValues.Dxa});if(index==0)cp.Append(new W.Shading{Val=W.ShadingPatternValues.Clear,Fill="E6EEF5"});var rp=new W.RunProperties(new W.FontSize{Val=wide?"17":"20"});if(index==0)rp.PrependChild(new W.Bold());row.Append(new W.TableCell(cp,new W.Paragraph(new W.Run(rp,new W.Text(i<values.Length?values[i]:"—"){Space=SpaceProcessingModeValues.Preserve}))));}table.Append(row);
            }
            body.Append(table,new W.Paragraph());
        }
        internal void EndSection(bool landscape)=>body.Append(new W.Paragraph(new W.ParagraphProperties(Section(landscape))));
        private static W.SectionProperties Section(bool landscape)=>new(new W.SectionType{Val=W.SectionMarkValues.NextPage},new W.PageSize{Width=landscape?16838U:11906U,Height=landscape?11906U:16838U,Orient=landscape?W.PageOrientationValues.Landscape:W.PageOrientationValues.Portrait},new W.PageMargin{Top=720,Bottom=720,Left=720U,Right=720U});
        internal void Image(string name,byte[] png)
        {
            Text($"Рисунок {imageId}. {name}");var part=main.AddImagePart(ImagePartType.Png);using(var stream=new MemoryStream(png))part.FeedData(stream);
            long cx=5900000,cy=2500000;if(png.Length>=24){int w=System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(16,4)),h=System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(20,4));if(w>0&&h>0){cy=(long)(cx*(double)h/w);if(cy>7500000){cx=(long)(cx*7500000d/cy);cy=7500000;}}}
            var drawing=new W.Drawing(new DW.Inline(new DW.Extent{Cx=cx,Cy=cy},new DW.DocProperties{Id=imageId++,Name=name},new DW.NonVisualGraphicFrameDrawingProperties(new A.GraphicFrameLocks{NoChangeAspect=true}),new A.Graphic(new A.GraphicData(new PIC.Picture(new PIC.NonVisualPictureProperties(new PIC.NonVisualDrawingProperties{Id=0U,Name=name},new PIC.NonVisualPictureDrawingProperties()),new PIC.BlipFill(new A.Blip{Embed=main.GetIdOfPart(part)},new A.Stretch(new A.FillRectangle())),new PIC.ShapeProperties(new A.Transform2D(new A.Offset{X=0,Y=0},new A.Extents{Cx=cx,Cy=cy}),new A.PresetGeometry(new A.AdjustValueList()){Preset=A.ShapeTypeValues.Rectangle}))){Uri="http://schemas.openxmlformats.org/drawingml/2006/picture"})));body.Append(new W.Paragraph(new W.Run(drawing)));
        }
        internal void Finish(){body.Append(Section(false));main.Document!.Save();}
        public void Dispose()=>document.Dispose();
    }
}
