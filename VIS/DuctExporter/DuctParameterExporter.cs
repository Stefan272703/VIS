using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Mechanical;
using Autodesk.Revit.DB.Plumbing;
using Autodesk.Revit.UI;
using OfficeOpenXml;
using VIS.DuctExporter;
//using System.Text.RegularExpressions;



namespace DuctParameterExporter_namespace
{
    [Transaction(TransactionMode.Manual)]
    internal class DuctParameterExporter : IExternalCommand
    {
        static AddInId addInId = new AddInId(new Guid("6468B41C-EF71-4968-957A-AC91F6BB2583"));

        [Obsolete]
        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
        {
            UIDocument uiDoc = commandData.Application.ActiveUIDocument;
            Document doc = uiDoc.Document;

            //var epplusAssembly = typeof(OfficeOpenXml.ExcelPackage).Assembly;
            //TaskDialog.Show("EPPlus Info", $"Загружена сборка: {epplusAssembly.FullName}");

            MainView_DuctParameterExporter_ mainview = new MainView_DuctParameterExporter_();
            mainview.ShowDialog();
            if (mainview.IsCancelled)
            {
                GC.Collect();      // Принудительный запуск GC
                GC.WaitForPendingFinalizers(); // Ждем завершения финализаторов
                GC.Collect();      // Повторно вызываем GC (иногда помогает)
                Thread.Sleep(50);  // Даем немного времени системе освободить память
                return Result.Cancelled;
            }
            if (mainview.IsOk)
            {
                //List<int> elementIds = view.numbers_;
                List<ElementId> elementIds = new List<ElementId>(); // сохраняем значения в ElementID
                foreach (var id in mainview.numbers_)
                {
                    ElementId elemid = new ElementId(id);
                    try
                    {
                        var catid = doc.GetElement(elemid).Category.Id.IntegerValue;
                        if (doc.GetElement(elemid) is Duct || catid == (int)BuiltInCategory.OST_DuctFitting
                            || doc.GetElement(elemid) is Pipe || catid == (int)BuiltInCategory.OST_PipeFitting) // Если это воздуховод или соединитель воздуховода
                        {
                            elementIds.Add(new ElementId(id));
                        }
                    }
                    catch
                    {
                        continue;
                    }
                }

                // Словарь<Имя_ситемы, Dictionary<Лист, Dictionary<ID_элемента,(Размер, Толщина стенки, Наименование)>>>
                Dictionary<string, Dictionary<string, Dictionary<string, (string, string, string,string)>>> dict = new Dictionary<string, Dictionary<string, Dictionary<string, (string, string, string,string)>>>();

                List<ViewSheet> sheets = new FilteredElementCollector(doc).OfClass(typeof(ViewSheet)).Cast<ViewSheet>().ToList(); // получаем список листов
                Dictionary<ViewSheet, List<Viewport>> viewportsInSheet = new Dictionary<ViewSheet, List<Viewport>>();// создаем пустой словарь хранения вьюпортов на листе

                var sortedSheets = sheets
                    .OrderBy(s =>
                    {
                        string num = s.SheetNumber;
                        var match = Regex.Match(num, @"(\d+)");
                        return match.Success ? int.Parse(match.Value) : int.MaxValue;
                    })
                    .ThenBy(s => s.SheetNumber)
                    .ThenBy(s => s.Name)
                    .ToList();

                foreach (ViewSheet sheet in sortedSheets)
                {

                    var viewportInSheetID = sheet.GetAllViewports();
                    ICollection<Viewport> viewports = new List<Viewport>();
                    foreach (var viewport in viewportInSheetID)
                    {
                        viewports.Add(doc.GetElement(viewport) as Viewport);

                    }
                    viewportsInSheet[sheet] = viewports.ToList(); // сохранение в словарь видов в определнный лист

                }



                foreach (var elementid in elementIds) // смотри каждый id
                {

                    // Условие с LVL_Имя системы
                    if (doc.GetElement(elementid).LookupParameter("LVL_Имя системы") != null // если данный параметр сущесвует 
                        && doc.GetElement(elementid).LookupParameter("LVL_Имя системы").AsValueString() != "") // и данный параметр не пустой
                    {
                        string str = doc.GetElement(elementid).LookupParameter("LVL_Имя системы")?.AsValueString() ?? "";

                        if (!dict.ContainsKey(str)) // если в словаре не содержит данного параметра
                        {
                            dict.Add(str, new Dictionary<string, Dictionary<string, (string, string, string, string)>>());
                        }

                        foreach (var sheet in viewportsInSheet)// смотри каждый лист
                        {
                            foreach (var viewport in sheet.Value) // смотри каждый вьюпорт на листе
                            {
                                Set_Sheet_ID_Size_Thick_Name_to_dict(str, elementid, sheet.Key, doc.GetElement(viewport.ViewId) as Autodesk.Revit.DB.View);
                            }

                        }

                    }
                    else if (doc.GetElement(elementid).LookupParameter("ADSK_Система_Имя") != null // если данный параметр сущесвует 
                        && doc.GetElement(elementid).LookupParameter("ADSK_Система_Имя").AsValueString() != "") // и данный параметр не пустой
                    {
                        string str = doc.GetElement(elementid).LookupParameter("ADSK_Система_Имя")?.AsValueString() ?? "";

                        if (!dict.ContainsKey(str)) // если в словаре не содержит данного параметра
                        {
                            dict.Add(str, new Dictionary<string, Dictionary<string, (string, string, string, string)>>());
                        }

                        foreach (var sheet in viewportsInSheet)// смотри каждый лист
                        {
                            foreach (var viewport in sheet.Value) // смотри каждый вьюпорт на листе
                            {
                                Set_Sheet_ID_Size_Thick_Name_to_dict(str, elementid, sheet.Key, doc.GetElement(viewport.ViewId) as Autodesk.Revit.DB.View);

                            }

                        }
                    }
                    // Иначе условие с ADSK_Имя системы
                    else if (doc.GetElement(elementid).LookupParameter("ADSK_Имя системы") != null) // если данный параметр сущесвует
                    {
                        string str = doc.GetElement(elementid).LookupParameter("ADSK_Имя системы")?.AsValueString() ?? "";

                        if (!dict.ContainsKey(str)) // если в словаре не содержит данного параметра
                        {
                            dict.Add(str, new Dictionary<string, Dictionary<string, (string, string, string, string)>>());
                        }

                        foreach (var sheet in viewportsInSheet)// смотри каждый лист
                        {
                            foreach (var viewport in sheet.Value) // смотри каждый вьюпорт на листе
                            {
                                Set_Sheet_ID_Size_Thick_Name_to_dict(str, elementid, sheet.Key, doc.GetElement(viewport.ViewId) as Autodesk.Revit.DB.View);

                            }

                        }
                    }

                    //Иначе, если ничего не нашел
                    else
                    {
                        //TaskDialog.Show("Нет праметра", $"У ID {elementid.IntegerValue} нет параметров LVL_Имя системы и ADSK_Имя системы и ADSK_Система_Имя");
                        string str = "";

                        if (!dict.ContainsKey(str)) // если в словаре не содержит данного параметра
                        {
                            dict.Add(str, new Dictionary<string, Dictionary<string, (string, string, string, string)>>());
                        }

                        foreach (var sheet in viewportsInSheet)// смотри каждый лист
                        {
                            foreach (var viewport in sheet.Value) // смотри каждый вьюпорт на листе
                            {
                                Set_Sheet_ID_Size_Thick_Name_to_dict(str, elementid, sheet.Key, doc.GetElement(viewport.ViewId) as Autodesk.Revit.DB.View);

                            }

                        }
                    }
                }



                // Проверка
                /*string lol = "";
                foreach(var name in dict)
                {
                    lol += name.Key.ToString() + "\n";
                    foreach (var sheet in name.Value)
                    {
                        lol += sheet.Key.ToString() + "\n";
                        foreach(var myid in sheet.Value)
                        {
                            lol += myid.Key.ToString() + "\n";
                            lol += myid.Value.Item1 + ",";
                            lol += myid.Value.Item2 + ",";
                            lol += myid.Value.Item3 + ".\n";
                        }
                        lol += "\n";
                    }
                    lol += "\n";
                }
                TaskDialog.Show("LOL", lol);*/

                //var sortedDict = new SortedDictionary<string, Dictionary<string, Dictionary<string, (string, string, string)>>>(dict);

                void Set_Sheet_ID_Size_Thick_Name_to_dict(string name_system, ElementId elemid, ViewSheet sheet, Autodesk.Revit.DB.View view)
                {
                    Element elem = doc.GetElement(elemid); // получаем элемент
                    BuiltInCategory category = (BuiltInCategory)elem.Category.Id.IntegerValue; // получаем категорию

                    var cur_elem = new FilteredElementCollector(doc, view.Id) // ищем элемент по категории на определнном виде
                        .OfCategory(category)
                        .WhereElementIsNotElementType().Where(myid => myid.Id.IntegerValue == elem.Id.IntegerValue); // проверяем, что на данном виде есть данный элемент

                    if (cur_elem.Count() != 0) // если данный элемент есть на виде, то cur_elem не пустой
                    {
                        string cur_elemid = cur_elem.First().Id.ToString();
                        string size = cur_elem.First().get_Parameter(BuiltInParameter.RBS_CALCULATED_SIZE).AsValueString();
                        string thick = " ";
                        string name = " ";

                        if (cur_elem.First().LookupParameter("ADSK_Толщина стенки") != null)
                        {
                            //thick = cur_elem.First().LookupParameter("ADSK_Толщина стенки").AsValueString();
                            double thick1 = cur_elem.First().LookupParameter("ADSK_Толщина стенки").AsDouble();
                            double thickInMM = UnitUtils.ConvertFromInternalUnits(thick1, UnitTypeId.Millimeters);
                            thick = thickInMM.ToString();
                        }
                        if (cur_elem.First().LookupParameter("ADSK_Наименование") != null)
                        {
                            name = cur_elem.First().LookupParameter("ADSK_Наименование").AsValueString();
                            if (name == string.Empty || name == null)
                            {
                                name = "";
                            }
                        }
                        double area_ = doc.GetElement(elemid).get_Parameter(BuiltInParameter.RBS_CURVE_SURFACE_AREA).AsDouble(); // площадь воздуховода
                        double area_double = UnitUtils.ConvertFromInternalUnits(area_, UnitTypeId.SquareMeters);
                        var area = area_double.ToString();


                        if (!dict[name_system].ContainsKey(sheet.Title)) dict[name_system].Add(sheet.Title, new Dictionary<string, (string, string, string, string)>());
                        if (!dict[name_system][sheet.Title].ContainsKey(cur_elemid)) dict[name_system][sheet.Title].Add(cur_elemid, (size, thick, name,area));
                    }
                    else
                    {
                        string cur_elemid = elemid.ToString();
                        string size = doc.GetElement(elemid).get_Parameter(BuiltInParameter.RBS_CALCULATED_SIZE).AsValueString();
                        string thick = " ";
                        string name = " ";

                        if (doc.GetElement(elemid).LookupParameter("ADSK_Толщина стенки") != null)
                        {
                            double thick1 = doc.GetElement(elemid).LookupParameter("ADSK_Толщина стенки").AsDouble();
                            double thickInMM = UnitUtils.ConvertFromInternalUnits(thick1, UnitTypeId.Millimeters);
                            thick = thickInMM.ToString();
                        }
                        if (doc.GetElement(elemid).LookupParameter("ADSK_Наименование") != null)
                        {
                            name = doc.GetElement(elemid).LookupParameter("ADSK_Наименование").AsValueString();
                            if(name == string.Empty || name == null)
                            {
                                name = "";
                            }
                        }
                        double area_ = doc.GetElement(elemid).get_Parameter(BuiltInParameter.RBS_CURVE_SURFACE_AREA).AsDouble(); // площадь воздуховода
                        double area_double = UnitUtils.ConvertFromInternalUnits(area_, UnitTypeId.SquareMeters);
                        var area = area_double.ToString();


                        if (!dict[name_system].ContainsKey(" ")) dict[name_system].Add(" ", new Dictionary<string, (string, string, string, string)>());
                        if (!dict[name_system][" "].ContainsKey(cur_elemid)) dict[name_system][" "].Add(cur_elemid, (size, thick, name, area));
                    }
                }


                // Открываем диалог сохранения файла
                #region

                    SaveFileDialog saveFileDialog = new SaveFileDialog
                    {
                        Title = "Сохранить Excel-файл",
                        Filter = "Excel файлы (*.xlsx)|*.xlsx",
                        FileName = "ParametersOfDuct.xlsx", // Значение по умолчанию
                        DefaultExt = "xlsx"
                    };

                    if (saveFileDialog.ShowDialog() != DialogResult.OK)
                    {
                        TaskDialog.Show("Отмена", "Сохранение отменено пользователем.");
                        return 0; // Если пользователь отменил — выход
                    }

                    string filePath = saveFileDialog.FileName; // Путь к файлу
                    ExcelPackage.LicenseContext = LicenseContext.NonCommercial;
                    #endregion
                    using (ExcelPackage package = new ExcelPackage())
                    {
                        // 🟢 Лист 1: "Свойства воздуховода"

                        // новый вид
                        ExcelWorksheet sheet1 = package.Workbook.Worksheets.Add("Свойства воздуховода"); // создаем лист в Excel 

                        // Устанавливаем текстовый формат для всех столбцов
                        for (int col = 1; col <= 7; col++)
                        {
                            sheet1.Column(col).Style.Numberformat.Format = "General";
                        }
                        int row = 1; // Начальная строка
                        sheet1.Cells[row, 1].Value = "ID";
                        sheet1.Cells[row, 2].Value = "Система";
                        sheet1.Cells[row, 3].Value = "Листы";
                        sheet1.Cells[row, 4].Value = "Размер";
                        sheet1.Cells[row, 5].Value = "ADSK_Толщина стенки";
                        sheet1.Cells[row, 6].Value = "ADSK_Наименование";
                        sheet1.Cells[row, 7].Value = "Площадь";
                        row++;
                        List<string> used_id = new List<string>();// список использованных ID
                        foreach (var name_system in dict)
                        {
                            foreach (var viewsheet in name_system.Value)
                            {
                                foreach (var elemid in viewsheet.Value)
                                {
                                    if (used_id.Contains(elemid.Key))
                                    {
                                        continue;
                                    }
                                    else
                                    {
                                        used_id.Add(elemid.Key);
                                    }
                                    sheet1.Cells[row, 1].Value = elemid.Key.ToString(); // ID
                                    sheet1.IgnoredErrors.Add(sheet1.Cells[row, 1]).NumberStoredAsText = true;
                                    sheet1.Cells[row, 2].Value = name_system.Key.ToString();//имя системы
                                    var str = "";
                                    foreach (var my_sheet in name_system.Value)
                                    {
                                        if (my_sheet.Key == " ") continue;
                                        //TaskDialog.Show("LOL", my_sheet.Key.ToString());
                                        str += my_sheet.Key + " | ";
                                        //sheet1.Cells[row,3].Value += my_sheet.Key + " | ";
                                    }
                                    sheet1.Cells[row, 3].Value = str;

                                    sheet1.Cells[row, 4].Value = elemid.Value.Item1.ToString(); // Размер
                                    //sheet1.Cells[row, 5].Style.Numberformat.Format = "0.0000";
                                    sheet1.Cells[row, 5].Value = elemid.Value.Item2; // ADSK_Толщина стенки
                                    sheet1.IgnoredErrors.Add(sheet1.Cells[row, 5]).NumberStoredAsText = true;
                                if(elemid.Value.Item3.ToString() != string.Empty)
                                    sheet1.Cells[row, 6].Value = elemid.Value.Item3.ToString(); // ADSK_Наименование

                                    // Площадь
                                    string rawInput = elemid.Value.Item4;
                                    string cleaned = Regex.Replace(rawInput, @"[^0-9.,\-]", "");
                                    cleaned = cleaned.Replace(",", ".");
                                    // Пытаемся сконвертировать
                                    if (double.TryParse(cleaned, NumberStyles.Any, CultureInfo.InvariantCulture, out double area))
                                    {
                                        // Округляем (например, до целого)
                                        double rounded = Math.Round(area,3);

                                        // Записываем в ячейку
                                        sheet1.Cells[row, 7].Value = rounded;
                                    }
                                    else
                                    {
                                        // В случае ошибки — можно записать 0 или оставить пустым
                                        sheet1.Cells[row, 7].Value = "Ошибка";
                                    }

                                    //sheet1.Cells[row, 7].Value = Math.Round(Convert.ToDouble(elemid.Value.Item4)); // Площадь
                                    sheet1.IgnoredErrors.Add(sheet1.Cells[row, 7]).NumberStoredAsText = true;
                                    row++;
                                }
                            }
                        }

                        // 🔵 Сохранение файла
                        package.SaveAs(new FileInfo(filePath));

                    

                    TaskDialog.Show("Экспорт", $"Файл сохранён:\n{filePath}");
                }

                return Result.Succeeded;
            }
            return Result.Succeeded;


        }
    }
}
