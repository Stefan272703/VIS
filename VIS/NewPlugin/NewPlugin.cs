using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Autodesk.Revit.Attributes;


//using Autodesk.Revit.Creation;
using Autodesk.Revit.DB;

using Autodesk.Revit.UI;
using OfficeOpenXml;
using OfficeOpenXml.Style;
using VIS.NewPlugin;

namespace NewPlugin_namespace
{
    [Transaction(TransactionMode.Manual)]
    internal class NewPlugin : IExternalCommand
    {
        private Dictionary<ElementId, HashSet<ElementId>> viewsInSheets_;
        private Dictionary<ElementId, HashSet<ElementId>> SchedulesInSheets_;
        // ID, категория, Код по классификатору, Описание по классификатору, Наименование листа, наименование вида
        private Dictionary<ElementId, HashSet<(string, string, string, string, string)>> elemsInViews = new Dictionary<ElementId, HashSet<(string, string, string, string, string)>>();
        private Dictionary<ElementId, HashSet<(string, string, string, string, string)>> elemsInSpecs = new Dictionary<ElementId, HashSet<(string, string, string, string, string)>>();


        static AddInId addInId = new AddInId(new Guid("E0FD9926-3343-44B2-9455-D4955B9035A2"));
        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
        {

            UIDocument uiDoc = commandData.Application.ActiveUIDocument;
            Document doc = uiDoc.Document;

           

            //Stopwatch stopwatch = Stopwatch.StartNew(); // засечка работы программы
            var sheet_one_only = new FilteredElementCollector(doc).OfClass(typeof(ViewSheet)).Cast<ViewSheet>().ToHashSet().First();
            View_parametersgroup view_Parametersgroup = new View_parametersgroup();
            foreach (Autodesk.Revit.DB.Parameter param in sheet_one_only.Parameters)
            {
                view_Parametersgroup.parameters.Add(param.Definition.Name);
            }
            //View_parametersgroup view_Parametersgroup = new View_parametersgroup();
            view_Parametersgroup.ShowDialog();
            //TaskDialog.Show("LOL", view_Parametersgroup.selected_parameter);

            if (view_Parametersgroup.IsOK)
            {
                GroupSheets.name_param = view_Parametersgroup.selected_parameter;
            }

            GroupSheets.Group_document = doc; // заносим данные для получения группы листов

            var group_sheets = GroupSheets.GetGroup_Sheets(); // запускаем функцию получения листов и к какой группе относится


            MainView mainView = new MainView(doc);
            mainView.ShowDialog();
            if (mainView.isCanceled)
            {
                //BrowserOrganization bros = BrowserOrganization.GetCurrentBrowserOrganizationForSheets(doc);
                //bros.GetFolderItems();
                return Result.Cancelled;
            }

            if (View_Classifiers.IsOK)
            {

            }

            // проверка выбраных листов с видами
            /*string check = "";
            foreach (var sheetId in View_Categories.viewsInsheet)
            {
                check += "Лист: " + (doc.GetElement(sheetId.Key) as ViewSheet).Title + "\n";
                foreach(var viewId in sheetId.Value)
                {
                    check += "Вид: " + (doc.GetElement(viewId)).Name + "\n";
                }
                check += "\n";
            }
            TaskDialog.Show("LOL", check);*/



            // Фильтры по выбранным категориям
            IList<ElementFilter> cat_filter = new List<ElementFilter>(); // создаем фильтр для хранения выбранных категорий 
            IList<ElementFilter> cat_code = new List<ElementFilter>(); // создаем фильтр для хранения выбранных кодов по классификатору 
            HashSet<string> codes_views = new HashSet<string>(); // список хранения кодов для видов
            HashSet<string> codes_specs = new HashSet<string>(); // список хранения кодоа для спецификаций
            foreach (var my_category in View_Categories.selected_categories)
            {
                ElementCategoryFilter filter_cat = new ElementCategoryFilter(my_category.Key);
                cat_filter.Add(filter_cat);
            }
            LogicalOrFilter logical_or_category = new LogicalOrFilter(cat_filter);
            // проверка

            // список параметров, которую используются в полях спецификации
            var Usable_params_In_Specs = new HashSet<string>();
            // получаем все элементы по выбранным категориям и кодам по классификатору на каждом виде (и в спецификации)
            foreach (var sheetId in View_Categories.viewsInsheet) // смотри каждый лист
            {
                foreach (var viewId in sheetId.Value) // смотрим каждый вид
                {
                    //if (doc.GetElement(viewId) is ViewSchedule) continue; // пропускаем спецификации
                    var elemsInView = new FilteredElementCollector(doc, viewId).WherePasses(logical_or_category)
                        .Where(x => View_Classifiers.Codes.Contains(doc.GetElement(x.GetTypeId())?.LookupParameter("Код по классификатору")?.AsString()))
                        .ToHashSet();
                    if (!(doc.GetElement(viewId) is ViewSchedule))
                    {
                        foreach (var elem in elemsInView)
                        {
                            string cat_name = elem.Category.Name;
                            string code_name = doc.GetElement(elem.GetTypeId()).LookupParameter("Код по классификатору").AsString();
                            codes_views.Add(code_name);
                            string code_description = doc.GetElement(elem.GetTypeId()).LookupParameter("Описание по классификатору").AsValueString();

                            ViewSheet sheet = doc.GetElement(sheetId.Key) as ViewSheet;
                            string name_sheet = sheet.Title;
                            string name_view = doc.GetElement(viewId).Name;

                            if (elemsInViews.ContainsKey(elem.Id))
                            {
                                elemsInViews[elem.Id].Add((cat_name, code_name, code_description, name_sheet, name_view));
                            }
                            else
                            {
                                elemsInViews.Add(elem.Id, new HashSet<(string, string, string, string, string)>());
                                elemsInViews[elem.Id].Add((cat_name, code_name, code_description, name_sheet, name_view));

                            }

                            if (elem is FamilyInstance)
                            {
                                //elemsOfViewNavis_views_new.Add(elemid);
                                var faminst = elem as FamilyInstance;
                                if (faminst.SuperComponent == null)
                                {
                                    HashSet<ElementId> collection = faminst.GetSubComponentIds().Where(x => logical_or_category.PassesFilter(doc.GetElement(x)))
                                                                                                .Where(x => View_Classifiers.Codes.Contains(doc.GetElement(doc.GetElement(x).GetTypeId())?.LookupParameter("Код по классификатору")?.AsString()))
                                                                                                .ToHashSet();
                                    //.Where(x => !doc.GetElement(x).Category.Name.Contains("Соединительные детали")).ToHashSet(); // получаем общие вложенные семейства родительского семейства

                                    foreach (var col_id in collection)
                                    {
                                        string cat_name_faminst = doc.GetElement(col_id).Category.Name;
                                        string code_name_faminst = doc.GetElement(doc.GetElement(col_id).GetTypeId()).LookupParameter("Код по классификатору").AsString();
                                        codes_views.Add(code_name_faminst);
                                        string code_description_faminst = doc.GetElement(doc.GetElement(col_id).GetTypeId()).LookupParameter("Описание по классификатору").AsValueString();

                                        ViewSheet sheet_faminst = doc.GetElement(sheetId.Key) as ViewSheet;
                                        string name_sheet_faminst = sheet.Title;
                                        string name_view_faminst = doc.GetElement(viewId).Name;

                                        if (elemsInViews.ContainsKey(col_id))
                                        {

                                            elemsInViews[col_id].Add((cat_name_faminst, code_name_faminst, code_description_faminst, name_sheet_faminst, name_view_faminst));
                                        }
                                        else
                                        {
                                            elemsInViews.Add(col_id, new HashSet<(string, string, string, string, string)>());
                                            elemsInViews[col_id].Add((cat_name_faminst, code_name_faminst, code_description_faminst, name_sheet_faminst, name_view_faminst));

                                        }
                                    }

                                }
                            }
                        }
                        
                    }
                    else
                    {

                        if ((doc.GetElement(viewId) is TableView))
                        {
                            var tabview = doc.GetElement(viewId) as TableView;
                            //var tabParameters = TableView.GetAvailableParameters(doc,);
                            //TaskDialog.Show("LOL", "Да это TableView");

                            var schedudableFields = (doc.GetElement(viewId) as ViewSchedule).Definition.GetSchedulableFields();

                            var fieldIds = (doc.GetElement(viewId) as ViewSchedule).Definition.GetFieldOrder();

                            var fieldInfo = new List<string>();

                            foreach(ScheduleFieldId fieldId in fieldIds)
                            {
                                ScheduleField field = (doc.GetElement(viewId) as ViewSchedule).Definition.GetField(fieldId);
                                string paramName = field.GetName();
                                string paramType = field.ParameterId.IntegerValue == -1 ? "Вычисляемое поле" : "Параметр";
                                Usable_params_In_Specs.Add(paramName);
                                fieldInfo.Add($"{paramName} ({paramType})");
                            }
                            //// Вывести результат
                            //TaskDialog.Show("Поля в спецификации",
                            //    $"Спецификация: {doc.GetElement(viewId).Name}\n\n" +
                            //    $"Поля (по порядку):\n{string.Join("\n", fieldInfo)}");

                        }
                        //else
                        //{
                        //    TaskDialog.Show("LOL", "Нет это не TableView");
                        //}



                        elemsInView = elemsInView.Where(x => !x.Category.Name.Contains("Соединительные детали")).ToHashSet();
                        foreach (var elem in elemsInView)
                        {
                            //if (elem.Id.IntegerValue == 1106073) TaskDialog.Show("LOL", "Да Спека");
                            string cat_name = elem.Category.Name;
                            if (cat_name.Contains("Соединительные детали")) continue;
                            string code_name = doc.GetElement(elem.GetTypeId()).LookupParameter("Код по классификатору").AsString();
                            codes_specs.Add(code_name);
                            string code_description = doc.GetElement(elem.GetTypeId()).LookupParameter("Описание по классификатору").AsValueString();

                            ViewSheet sheet = doc.GetElement(sheetId.Key) as ViewSheet;
                            string name_sheet = sheet.Title;
                            string name_view = doc.GetElement(viewId).Name;

                            if (elemsInSpecs.ContainsKey(elem.Id))
                            {

                                elemsInSpecs[elem.Id].Add((cat_name, code_name, code_description, name_sheet, name_view));
                            }
                            else
                            {
                                elemsInSpecs.Add(elem.Id, new HashSet<(string, string, string, string, string)>());
                                elemsInSpecs[elem.Id].Add((cat_name, code_name, code_description, name_sheet, name_view));

                            }
                        }
                    }
                }
            }
            /*foreach (var elemId in elemsInSpecs)
            {
                if (elemId.Key.IntegerValue == 1106073) TaskDialog.Show("LOL","Да");
            }*/

            HashSet<ElementId> elemsOfViewNavis_views = new HashSet<ElementId>();
            HashSet<ElementId> elemsOfViewNavis_specs = new HashSet<ElementId>();

            // получаем элементы Navis с выбранными категориями и кодами по классификатору
            Autodesk.Revit.DB.View viewNavis = null;
            try
            {
                viewNavis = new FilteredElementCollector(doc).OfClass(typeof(Autodesk.Revit.DB.View)).Cast<Autodesk.Revit.DB.View>().Where(x => x.Name == "Navisworks").First(); // Находим вид с NavisWorks

                elemsOfViewNavis_views = new FilteredElementCollector(doc, viewNavis.Id).WherePasses(logical_or_category).ToElementIds()
                                                                      .Where(x => View_Classifiers.Codes.Contains(doc.GetElement(doc.GetElement(x).GetTypeId())?.LookupParameter("Код по классификатору")?.AsString()))
                                                                      //.Where(x => codes_views.Contains(doc.GetElement(doc.GetElement(x).GetTypeId())?.LookupParameter("Код по классификатору")?.AsString()))
                                                                      .ToHashSet();

                elemsOfViewNavis_specs = new FilteredElementCollector(doc, viewNavis.Id).WherePasses(logical_or_category).ToElementIds()
                                                                                        .Where(x => View_Classifiers.Codes.Contains(doc.GetElement(doc.GetElement(x).GetTypeId())?.LookupParameter("Код по классификатору")?.AsString()))
                                                                                        .Where(x => !doc.GetElement(x).Category.Name.Contains("Соединительные детали"))
                                                                          .ToHashSet();
            }
            catch (Exception)
            {
                TaskDialog.Show("NavisWorks", "В данном проекте отсутствует вид Navisworks или назван неправильно");

            }

            

            var elemsOfViewNavis_views_new = new HashSet<ElementId>();
            var elemsOfViewNavis_specs_new = new HashSet<ElementId>();
            foreach (var elemid in elemsOfViewNavis_views) // получаем еще общие вложенные семейства
            {

                if (doc.GetElement(elemid) is FamilyInstance)
                {
                    elemsOfViewNavis_views_new.Add(elemid);
                    var faminst = doc.GetElement(elemid) as FamilyInstance;
                    if (faminst.SuperComponent == null)
                    {
                        HashSet<ElementId> collection = faminst.GetSubComponentIds().Where(x => logical_or_category.PassesFilter(doc.GetElement(x))).Where(x => View_Classifiers.Codes.Contains(doc.GetElement(doc.GetElement(x).GetTypeId())?.LookupParameter("Код по классификатору")?.AsString())).ToHashSet();
                                                                                    //.Where(x => !doc.GetElement(x).Category.Name.Contains("Соединительные детали")).ToHashSet(); // получаем общие вложенные семейства родительского семейства

                        foreach (var col in collection) elemsOfViewNavis_views_new.Add(col);

                    }
                }
                else
                {
                    elemsOfViewNavis_views_new.Add(elemid);
                }
            }

            foreach (var elemid in elemsOfViewNavis_specs) // получаем еще общие вложенные семейства
            {
                
                if (doc.GetElement(elemid) is FamilyInstance)
                {
                    elemsOfViewNavis_specs_new.Add(elemid);
                    var faminst = doc.GetElement(elemid) as FamilyInstance;
                    if (faminst.SuperComponent == null)
                    {
                        HashSet<ElementId> collection = faminst.GetSubComponentIds().Where(x => logical_or_category.PassesFilter(doc.GetElement(x))).Where(x => View_Classifiers.Codes.Contains(doc.GetElement(doc.GetElement(x).GetTypeId())?.LookupParameter("Код по классификатору")?.AsString()))
                                                                                    .Where(x => !doc.GetElement(x).Category.Name.Contains("Соединительные детали")).ToHashSet(); // получаем общие вложенные семейства родительского семейства

                        foreach (var col in collection) elemsOfViewNavis_specs_new.Add(col);

                    }
                }
                else
                {
                    elemsOfViewNavis_specs_new.Add(elemid);
                }
            }
            //string check = "";
            //TaskDialog.Show("LOL","Проверка");
            /*foreach (var elemid in elemsOfViewNavis_specs_new)
            {
                if (elemid.IntegerValue == 1106073) TaskDialog.Show("LOL", "Есть данный ID" + doc.GetElement(elemid).Category.Name);
            }*/
            var checkelemsViews_Navis = GetElems_CheckingViews_Navis(elemsInViews, elemsOfViewNavis_views_new, doc);
            var checkelemsNavis_Views = GetElems_CheckingNavis_Views(elemsInViews, elemsOfViewNavis_views_new, doc); // в разарботке
            var checkelemsSpecs_Navis = GetElems_CheckingSpecs_Navis(elemsInSpecs, elemsOfViewNavis_specs_new, doc);
            var checkelemsNavis_Specs = GetElems_CheckingNavis_Specs(elemsInSpecs, elemsOfViewNavis_specs_new, doc); // в разработке

            var checkDuplicatesInSpecs = GetDublicate_Elems_In_Specs(elemsInSpecs);
            var checkelems_Views_Specs_spec = GetElems_Checking_Views_Specs(elemsInViews, elemsInSpecs, true, doc); // проверка спецификаций
            var checkelems_Views_Specs_view = GetElems_Checking_Views_Specs(elemsInViews, elemsInSpecs, false, doc); // проверка видов

            #region
            SaveFileDialog saveFileDialog = new SaveFileDialog
            {
                Title = "Сохранить Excel-файл",
                Filter = "Excel файлы (*.xlsx)|*.xlsx",
                FileName = "unaccountedElements.xlsx", // Значение по умолчанию
                DefaultExt = "xlsx"
            };

            if (saveFileDialog.ShowDialog() != DialogResult.OK)
            {
                TaskDialog.Show("Отмена", "Сохранение отменено пользователем.");
                return 0; // Если пользователь отменил — выход
            }

            string filePath = saveFileDialog.FileName; // Путь к файлу
            ExcelPackage.LicenseContext = LicenseContext.NonCommercial;
            
            using (ExcelPackage package = new ExcelPackage())
            {
                var execute = new HashSet<string>();
                execute.Add("ID");
                execute.Add("Категория");
                execute.Add("Код по классификатору");
                execute.Add("Описание по классификатору");
                execute.Add("Объем");
                execute.Add("Площадь");
                execute.Add("Длина");
                execute.Add("Количество");
                execute.Add("ADSK_Позиция");
                execute.Add("ADSK_Наименование");
                execute.Add("ADSK_Марка");
                execute.Add("ADSK_Код изделия");
                execute.Add("ADSK_Завод-изготовитель");
                execute.Add("ADSK_Единица измерения");
                execute.Add("ADSK_количество");
                execute.Add("ADSK_Масса_Текст");
                execute.Add("ADSK_Масса");
                execute.Add("LVL_Учитывать в спецификации_Текст");
                execute.Add("Имя семейства");
                execute.Add("Имя типоразмера");
                execute.Add("Рабочий набор");

                // удаляем совпадающиеся параметры спецификации
                foreach (var param in execute)
                {
                    if(Usable_params_In_Specs.Contains(param)) Usable_params_In_Specs.Remove(param);
                }

                int row = 1;
                // Планы и схемы
                ExcelWorksheet sheet1 = package.Workbook.Worksheets.Add("Проверка листов с Navis");
                if (checkelemsViews_Navis.Count() == 0 && checkelemsNavis_Views.Count() == 0) sheet1.Cells[1, 1].Value = "Ошибки нет. Все элементы отображены на листах!";
                else
                {
                    string checking_Views_1 = "";
                    string checking_Navis_1 = "";
                    row = 1;
                    sheet1.Cells[row, 1].Value = "Тип ошибки";
                    //sheet1.Cells[row, 1].Value = "Ошибка! На оформленных листах нет данного элемента";
                    //row++;
                    sheet1.Cells[row, 2].Value = "ID";
                    sheet1.Cells[row, 3].Value = "Категория";
                    sheet1.Cells[row, 4].Value = "Код по классификатору";
                    sheet1.Cells[row, 5].Value = "Описание по классификатору";
                    sheet1.Cells[row, 6].Value = "Объем, м3";
                    sheet1.Cells[row, 7].Value = "Площадь, м2";
                    sheet1.Cells[row, 8].Value = "Длина, м";
                    sheet1.Cells[row, 9].Value = "Количество";
                    sheet1.Cells[row, 10].Value = "ADSK_Позиция";
                    sheet1.Cells[row, 11].Value = "ADSK_Наименование";
                    sheet1.Cells[row, 12].Value = "ADSK_Марка";
                    sheet1.Cells[row, 13].Value = "ADSK_Код изделия";
                    sheet1.Cells[row, 14].Value = "ADSK_Завод-изготовитель";
                    sheet1.Cells[row, 15].Value = "ADSK_Единица измерения";
                    sheet1.Cells[row, 16].Value = "ADSK_количество";
                    sheet1.Cells[row, 17].Value = "ADSK_Масса_Текст";
                    sheet1.Cells[row, 18].Value = "ADSK_Масса";
                    sheet1.Cells[row, 19].Value = "LVL_Учитывать в спецификации_Текст";
                    sheet1.Cells[row, 20].Value = "Имя семейства";
                    sheet1.Cells[row, 21].Value = "Имя типоразмера";
                    sheet1.Cells[row, 22].Value = "Рабочий набор";

                    int Col = 23;
                    row++;
                    foreach (var elemId in checkelemsViews_Navis)
                    {
                        checking_Views_1 += elemId.IntegerValue.ToString() + ";";
                        string volume = "";// объем
                        if (doc.GetElement(elemId).LookupParameter("Объем") != null)
                        {

                            double volume_d = doc.GetElement(elemId).LookupParameter("Объем").AsDouble();
                            double VolumeM3 = Math.Round(UnitUtils.ConvertFromInternalUnits(volume_d, UnitTypeId.CubicMeters), 4);
                            volume = VolumeM3.ToString();

                        }
                        string square = ""; // площадь
                        if (doc.GetElement(elemId).LookupParameter("Площадь") != null)
                        {
                            double square_d = doc.GetElement(elemId).LookupParameter("Площадь").AsDouble();
                            double squareM2 = Math.Round(UnitUtils.ConvertFromInternalUnits(square_d, UnitTypeId.SquareMeters), 4);
                            square = squareM2.ToString();
                        }
                        string length = "";
                        if (doc.GetElement(elemId).LookupParameter("Длина") != null)
                        {
                            double length_d = doc.GetElement(elemId).LookupParameter("Длина").AsDouble();
                            double lengthM = Math.Round(UnitUtils.ConvertFromInternalUnits(length_d, UnitTypeId.Meters), 4);
                            length = lengthM.ToString();
                        }


                        sheet1.Cells[row, 1].Value = "Ошибка! На оформленных листах нет данного элемента";
                        sheet1.Cells[row, 2].Value = elemId.ToString();
                        sheet1.Cells[row, 3].Value = doc.GetElement(elemId).Category.Name;
                        sheet1.Cells[row, 4].Value = doc.GetElement(doc.GetElement(elemId).GetTypeId()).LookupParameter("Код по классификатору").AsValueString();
                        sheet1.Cells[row, 5].Value = doc.GetElement(doc.GetElement(elemId).GetTypeId()).LookupParameter("Описание по классификатору").AsValueString();
                        sheet1.Cells[row, 6].Value = volume;
                        sheet1.Cells[row, 7].Value = square;
                        sheet1.Cells[row, 8].Value = length;
                        sheet1.Cells[row, 9].Value = "1";
                        if (doc.GetElement(elemId).LookupParameter("ADSK_Позиция") != null) sheet1.Cells[row, 10].Value = doc.GetElement(elemId).LookupParameter("ADSK_Позиция").AsValueString();
                        if (doc.GetElement(elemId).LookupParameter("ADSK_Наименование") != null) sheet1.Cells[row, 11].Value = doc.GetElement(elemId).LookupParameter("ADSK_Наименование").AsValueString();
                        if (doc.GetElement(elemId).LookupParameter("ADSK_Марка") != null) sheet1.Cells[row, 12].Value = doc.GetElement(elemId).LookupParameter("ADSK_Марка").AsValueString();
                        if (doc.GetElement(elemId).LookupParameter("ADSK_Код изделия") != null) sheet1.Cells[row, 13].Value = doc.GetElement(elemId).LookupParameter("ADSK_Код изделия").AsValueString();
                        if (doc.GetElement(elemId).LookupParameter("ADSK_Завод-изготовитель") != null) sheet1.Cells[row, 14].Value = doc.GetElement(elemId).LookupParameter("ADSK_Завод-изготовитель").AsValueString();
                        if (doc.GetElement(elemId).LookupParameter("ADSK_Единица измерения") != null) sheet1.Cells[row, 15].Value = doc.GetElement(elemId).LookupParameter("ADSK_Единица измерения").AsValueString();
                        if (doc.GetElement(elemId).LookupParameter("ADSK_количество") != null) sheet1.Cells[row, 16].Value = doc.GetElement(elemId).LookupParameter("ADSK_количество").AsValueString();
                        if (doc.GetElement(elemId).LookupParameter("ADSK_Масса_Текст") != null) sheet1.Cells[row, 17].Value = doc.GetElement(elemId).LookupParameter("ADSK_Масса_Текст").AsValueString();
                        if (doc.GetElement(elemId).LookupParameter("ADSK_Масса") != null) sheet1.Cells[row, 18].Value = doc.GetElement(elemId).LookupParameter("ADSK_Масса").AsValueString();
                        if (doc.GetElement(elemId).LookupParameter("LVL_Учитывать в спецификации_Текст") != null) sheet1.Cells[row, 19].Value = doc.GetElement(elemId).LookupParameter("LVL_Учитывать в спецификации_Текст").AsValueString();
                        if (doc.GetElement(doc.GetElement(elemId).GetTypeId()).LookupParameter("Имя семейства") != null) sheet1.Cells[row, 20].Value = doc.GetElement(doc.GetElement(elemId).GetTypeId()).LookupParameter("Имя семейства").AsValueString();
                        if (doc.GetElement(doc.GetElement(elemId).GetTypeId()).LookupParameter("Имя типа") != null) sheet1.Cells[row, 21].Value = doc.GetElement(doc.GetElement(elemId).GetTypeId()).LookupParameter("Имя типа").AsValueString();
                        
                        if (doc.GetElement(elemId).LookupParameter("Рабочий набор") != null) 
                            sheet1.Cells[row, 22].Value = doc.GetElement(elemId).LookupParameter("Рабочий набор").AsValueString();
                        else if (doc.GetElement(doc.GetElement(elemId).GetTypeId()).LookupParameter("Рабочий набор") != null) 
                            sheet1.Cells[row, 22].Value = doc.GetElement(doc.GetElement(elemId).GetTypeId()).LookupParameter("Рабочий набор").AsValueString();


                            row++;
                    }
                    // Проверка Navis с листами
                    foreach (var elemId in checkelemsNavis_Views)
                    {
                        checking_Navis_1 += elemId.Key.IntegerValue.ToString() + ";";
                        string volume = "";// объем
                        if (doc.GetElement(elemId.Key).LookupParameter("Объем") != null)
                        {

                            double volume_d = doc.GetElement(elemId.Key).LookupParameter("Объем").AsDouble();
                            double VolumeM3 = Math.Round(UnitUtils.ConvertFromInternalUnits(volume_d, UnitTypeId.CubicMeters), 4);
                            volume = VolumeM3.ToString();

                        }
                        string square = ""; // площадь
                        if (doc.GetElement(elemId.Key).LookupParameter("Площадь") != null)
                        {
                            double square_d = doc.GetElement(elemId.Key).LookupParameter("Площадь").AsDouble();
                            double squareM2 = Math.Round(UnitUtils.ConvertFromInternalUnits(square_d, UnitTypeId.SquareMeters), 4);
                            square = squareM2.ToString();
                        }
                        string length = "";
                        if (doc.GetElement(elemId.Key).LookupParameter("Длина") != null)
                        {
                            double length_d = doc.GetElement(elemId.Key).LookupParameter("Длина").AsDouble();
                            double lengthM = Math.Round(UnitUtils.ConvertFromInternalUnits(length_d, UnitTypeId.Meters), 4);
                            length = lengthM.ToString();
                        }


                        sheet1.Cells[row, 1].Value = "Ошибка! На виде Navisworks отображены не все элементы! Проверьте настройку вида!";
                        sheet1.Cells[row, 2].Value = elemId.Key.IntegerValue.ToString();
                        sheet1.Cells[row, 3].Value = doc.GetElement(elemId.Key).Category.Name;
                        sheet1.Cells[row, 4].Value = doc.GetElement(doc.GetElement(elemId.Key).GetTypeId()).LookupParameter("Код по классификатору").AsValueString();
                        sheet1.Cells[row, 5].Value = doc.GetElement(doc.GetElement(elemId.Key).GetTypeId()).LookupParameter("Описание по классификатору").AsValueString();
                        sheet1.Cells[row, 6].Value = volume;
                        sheet1.Cells[row, 7].Value = square;
                        sheet1.Cells[row, 8].Value = length;
                        sheet1.Cells[row, 9].Value = "1";
                        if (doc.GetElement(elemId.Key).LookupParameter("ADSK_Позиция") != null) sheet1.Cells[row, 10].Value = doc.GetElement(elemId.Key).LookupParameter("ADSK_Позиция").AsValueString();
                        if (doc.GetElement(elemId.Key).LookupParameter("ADSK_Наименование") != null) sheet1.Cells[row, 11].Value = doc.GetElement(elemId.Key).LookupParameter("ADSK_Наименование").AsValueString();
                        if (doc.GetElement(elemId.Key).LookupParameter("ADSK_Марка") != null) sheet1.Cells[row, 12].Value = doc.GetElement(elemId.Key).LookupParameter("ADSK_Марка").AsValueString();
                        if (doc.GetElement(elemId.Key).LookupParameter("ADSK_Код изделия") != null) sheet1.Cells[row, 13].Value = doc.GetElement(elemId.Key).LookupParameter("ADSK_Код изделия").AsValueString();
                        if (doc.GetElement(elemId.Key).LookupParameter("ADSK_Завод-изготовитель") != null) sheet1.Cells[row, 14].Value = doc.GetElement(elemId.Key).LookupParameter("ADSK_Завод-изготовитель").AsValueString();
                        if (doc.GetElement(elemId.Key).LookupParameter("ADSK_Единица измерения") != null) sheet1.Cells[row, 15].Value = doc.GetElement(elemId.Key).LookupParameter("ADSK_Единица измерения").AsValueString();
                        if (doc.GetElement(elemId.Key).LookupParameter("ADSK_количество") != null) sheet1.Cells[row, 16].Value = doc.GetElement(elemId.Key).LookupParameter("ADSK_количество").AsValueString();
                        if (doc.GetElement(elemId.Key).LookupParameter("ADSK_Масса_Текст") != null) sheet1.Cells[row, 17].Value = doc.GetElement(elemId.Key).LookupParameter("ADSK_Масса_Текст").AsValueString();
                        if (doc.GetElement(elemId.Key).LookupParameter("ADSK_Масса") != null) sheet1.Cells[row, 18].Value = doc.GetElement(elemId.Key).LookupParameter("ADSK_Масса").AsValueString();
                        if (doc.GetElement(elemId.Key).LookupParameter("LVL_Учитывать в спецификации_Текст") != null) sheet1.Cells[row, 19].Value = doc.GetElement(elemId.Key).LookupParameter("LVL_Учитывать в спецификации_Текст").AsValueString();
                        if (doc.GetElement(doc.GetElement(elemId.Key).GetTypeId()).LookupParameter("Имя семейства") != null) sheet1.Cells[row, 20].Value = doc.GetElement(doc.GetElement(elemId.Key).GetTypeId()).LookupParameter("Имя семейства").AsValueString();
                        if (doc.GetElement(doc.GetElement(elemId.Key).GetTypeId()).LookupParameter("Имя типа") != null) sheet1.Cells[row, 21].Value = doc.GetElement(doc.GetElement(elemId.Key).GetTypeId()).LookupParameter("Имя типа").AsValueString();
                        
                        
                        if (doc.GetElement(elemId.Key).LookupParameter("Рабочий набор") != null)
                            sheet1.Cells[row, 22].Value = doc.GetElement(elemId.Key).LookupParameter("Рабочий набор").AsValueString();
                        else if (doc.GetElement(doc.GetElement(elemId.Key).GetTypeId()).LookupParameter("Рабочий набор") != null)
                            sheet1.Cells[row, 22].Value = doc.GetElement(doc.GetElement(elemId.Key).GetTypeId()).LookupParameter("Рабочий набор").AsValueString();


                        row++;
                    }
                    sheet1.Cells[row, 1].Value = checking_Views_1;
                    row++;
                    sheet1.Cells[row, 1].Value = checking_Navis_1;
                }


                ExcelWorksheet sheet2 = package.Workbook.Worksheets.Add("Проверка СО с Navis");
                string checking_Specs_2 = "";
                string checking_Navis_2 = "";
                if (checkelemsSpecs_Navis.Count() == 0 && checkelemsNavis_Specs.Count() == 0) sheet2.Cells[1, 1].Value = "Ошибки нет. Все элементы учтены в спецификациях!";
                else
                {
                    row = 1;
                    sheet2.Cells[row, 1].Value = "Тип ошибки";
                    //sheet2.Cells[row, 1].Value = "Ошибка! В ведомостях и спецификациях учтены не все элементы!";
                    //row++;
                    sheet2.Cells[row, 2].Value = "ID";
                    sheet2.Cells[row, 3].Value = "Категория";
                    sheet2.Cells[row, 4].Value = "Код по классификатору";
                    sheet2.Cells[row, 5].Value = "Описание по классификатору";
                    sheet2.Cells[row, 6].Value = "Объем, м3";
                    sheet2.Cells[row, 7].Value = "Площадь, м2";
                    sheet2.Cells[row, 8].Value = "Длина, м";
                    sheet2.Cells[row, 9].Value = "Количество";
                    sheet2.Cells[row, 10].Value = "ADSK_Позиция";
                    sheet2.Cells[row, 11].Value = "ADSK_Наименование";
                    sheet2.Cells[row, 12].Value = "ADSK_Марка";
                    sheet2.Cells[row, 13].Value = "ADSK_Код изделия";
                    sheet2.Cells[row, 14].Value = "ADSK_Завод-изготовитель";
                    sheet2.Cells[row, 15].Value = "ADSK_Единица измерения";
                    sheet2.Cells[row, 16].Value = "ADSK_количество";
                    sheet2.Cells[row, 17].Value = "ADSK_Масса_Текст";
                    sheet2.Cells[row, 18].Value = "ADSK_Масса";
                    sheet2.Cells[row, 19].Value = "LVL_Учитывать в спецификации_Текст";
                    sheet2.Cells[row, 20].Value = "Имя семейства";
                    sheet2.Cells[row, 21].Value = "Имя типоразмера";
                    sheet2.Cells[row, 22].Value = "Рабочий набор";
                    int Col = 23;
                    foreach (var param in Usable_params_In_Specs)
                    {
                        sheet2.Cells[row, Col].Value = param;
                        sheet2.Cells[row, Col].Style.Fill.PatternType = ExcelFillStyle.Solid; // Обязательный шаг
                        sheet2.Cells[row, Col].Style.Fill.BackgroundColor.SetColor(System.Drawing.Color.LightGray);
                        Col++;
                    }

                    row++;
                    foreach (var elemId in checkelemsSpecs_Navis)
                    {
                        Col = 23;

                        checking_Specs_2 += elemId.IntegerValue.ToString() + ";";
                        string volume = "";// объем
                        if (doc.GetElement(elemId).LookupParameter("Объем") != null)
                        {

                            double volume_d = doc.GetElement(elemId).LookupParameter("Объем").AsDouble();
                            double VolumeM3 = Math.Round(UnitUtils.ConvertFromInternalUnits(volume_d, UnitTypeId.CubicMeters), 4);
                            volume = VolumeM3.ToString();

                        }
                        string square = ""; // площадь
                        if (doc.GetElement(elemId).LookupParameter("Площадь") != null)
                        {
                            double square_d = doc.GetElement(elemId).LookupParameter("Площадь").AsDouble();
                            double squareM2 = Math.Round(UnitUtils.ConvertFromInternalUnits(square_d, UnitTypeId.SquareMeters), 4);
                            square = squareM2.ToString();
                        }
                        string length = "";
                        if (doc.GetElement(elemId).LookupParameter("Длина") != null)
                        {
                            double length_d = doc.GetElement(elemId).LookupParameter("Длина").AsDouble();
                            double lengthM = Math.Round(UnitUtils.ConvertFromInternalUnits(length_d, UnitTypeId.Meters), 4);
                            length = lengthM.ToString();
                        }
                        sheet2.Cells[row, 1].Value = "Ошибка! В спецификациях нет данного элемента!";
                        sheet2.Cells[row, 2].Value = elemId.ToString();
                        sheet2.Cells[row, 3].Value = doc.GetElement(elemId).Category.Name;
                        sheet2.Cells[row, 4].Value = doc.GetElement(doc.GetElement(elemId).GetTypeId()).LookupParameter("Код по классификатору").AsValueString();
                        sheet2.Cells[row, 5].Value = doc.GetElement(doc.GetElement(elemId).GetTypeId()).LookupParameter("Описание по классификатору").AsValueString();
                        sheet2.Cells[row, 6].Value = volume;
                        sheet2.Cells[row, 7].Value = square;
                        sheet2.Cells[row, 8].Value = length;
                        sheet2.Cells[row, 9].Value = "1";
                        if (doc.GetElement(elemId).LookupParameter("ADSK_Позиция") != null) sheet2.Cells[row, 10].Value = doc.GetElement(elemId).LookupParameter("ADSK_Позиция").AsValueString();
                        if (doc.GetElement(elemId).LookupParameter("ADSK_Наименование") != null) sheet2.Cells[row, 11].Value = doc.GetElement(elemId).LookupParameter("ADSK_Наименование").AsValueString();
                        if (doc.GetElement(elemId).LookupParameter("ADSK_Марка") != null) sheet2.Cells[row, 12].Value = doc.GetElement(elemId).LookupParameter("ADSK_Марка").AsValueString();
                        if (doc.GetElement(elemId).LookupParameter("ADSK_Код изделия") != null) sheet2.Cells[row, 13].Value = doc.GetElement(elemId).LookupParameter("ADSK_Код изделия").AsValueString();
                        if (doc.GetElement(elemId).LookupParameter("ADSK_Завод-изготовитель") != null) sheet2.Cells[row, 14].Value = doc.GetElement(elemId).LookupParameter("ADSK_Завод-изготовитель").AsValueString();
                        if (doc.GetElement(elemId).LookupParameter("ADSK_Единица измерения") != null) sheet2.Cells[row, 15].Value = doc.GetElement(elemId).LookupParameter("ADSK_Единица измерения").AsValueString();
                        if (doc.GetElement(elemId).LookupParameter("ADSK_количество") != null) sheet2.Cells[row, 16].Value = doc.GetElement(elemId).LookupParameter("ADSK_количество").AsValueString();
                        if (doc.GetElement(elemId).LookupParameter("ADSK_Масса_Текст") != null) sheet2.Cells[row, 17].Value = doc.GetElement(elemId).LookupParameter("ADSK_Масса_Текст").AsValueString();
                        if (doc.GetElement(elemId).LookupParameter("ADSK_Масса") != null) sheet2.Cells[row, 18].Value = doc.GetElement(elemId).LookupParameter("ADSK_Масса").AsValueString();
                        if (doc.GetElement(elemId).LookupParameter("LVL_Учитывать в спецификации_Текст") != null) sheet2.Cells[row, 19].Value = doc.GetElement(elemId).LookupParameter("LVL_Учитывать в спецификации_Текст").AsValueString();
                        if (doc.GetElement(doc.GetElement(elemId).GetTypeId()).LookupParameter("Имя семейства") != null) sheet2.Cells[row, 20].Value = doc.GetElement(doc.GetElement(elemId).GetTypeId()).LookupParameter("Имя семейства").AsValueString();
                        if (doc.GetElement(doc.GetElement(elemId).GetTypeId()).LookupParameter("Имя типа") != null) sheet2.Cells[row, 21].Value = doc.GetElement(doc.GetElement(elemId).GetTypeId()).LookupParameter("Имя типа").AsValueString();
                        
                        
                        
                        if (doc.GetElement(elemId).LookupParameter("Рабочий набор") != null)
                            sheet2.Cells[row, 22].Value = doc.GetElement(elemId).LookupParameter("Рабочий набор").AsValueString();
                        else if (doc.GetElement(doc.GetElement(elemId).GetTypeId()).LookupParameter("Рабочий набор") != null)
                            sheet2.Cells[row, 22].Value = doc.GetElement(doc.GetElement(elemId).GetTypeId()).LookupParameter("Рабочий набор").AsValueString();

                        foreach (var param in Usable_params_In_Specs)
                        {
                            if (doc.GetElement(elemId).LookupParameter(param) != null)
                                sheet2.Cells[row, Col].Value = doc.GetElement(elemId).LookupParameter(param).AsValueString();
                            else if (doc.GetElement(doc.GetElement(elemId).GetTypeId()).LookupParameter(param) != null)
                                sheet2.Cells[row, Col].Value = doc.GetElement(doc.GetElement(elemId).GetTypeId()).LookupParameter(param).AsValueString();
                            Col++;
                        }



                        row++;
                    }
                    foreach (var elemId in checkelemsNavis_Specs)
                    {
                        Col = 23;
                        checking_Navis_2 += elemId.Key.IntegerValue.ToString() + ";";
                        string volume = "";// объем
                        if (doc.GetElement(elemId.Key).LookupParameter("Объем") != null)
                        {

                            double volume_d = doc.GetElement(elemId.Key).LookupParameter("Объем").AsDouble();
                            double VolumeM3 = Math.Round(UnitUtils.ConvertFromInternalUnits(volume_d, UnitTypeId.CubicMeters), 4);
                            volume = VolumeM3.ToString();

                        }
                        string square = ""; // площадь
                        if (doc.GetElement(elemId.Key).LookupParameter("Площадь") != null)
                        {
                            double square_d = doc.GetElement(elemId.Key).LookupParameter("Площадь").AsDouble();
                            double squareM2 = Math.Round(UnitUtils.ConvertFromInternalUnits(square_d, UnitTypeId.SquareMeters), 4);
                            square = squareM2.ToString();
                        }
                        string length = "";
                        if (doc.GetElement(elemId.Key).LookupParameter("Длина") != null)
                        {
                            double length_d = doc.GetElement(elemId.Key).LookupParameter("Длина").AsDouble();
                            double lengthM = Math.Round(UnitUtils.ConvertFromInternalUnits(length_d, UnitTypeId.Meters), 4);
                            length = lengthM.ToString();
                        }


                        sheet2.Cells[row, 1].Value = "Ошибка! На виде Navisworks отображены не все элементы! Проверьте настройку вида!";
                        sheet2.Cells[row, 2].Value = elemId.Key.IntegerValue.ToString();
                        sheet2.Cells[row, 3].Value = doc.GetElement(elemId.Key).Category.Name;
                        sheet2.Cells[row, 4].Value = doc.GetElement(doc.GetElement(elemId.Key).GetTypeId()).LookupParameter("Код по классификатору").AsValueString();
                        sheet2.Cells[row, 5].Value = doc.GetElement(doc.GetElement(elemId.Key).GetTypeId()).LookupParameter("Описание по классификатору").AsValueString();
                        sheet2.Cells[row, 6].Value = volume;
                        sheet2.Cells[row, 7].Value = square;
                        sheet2.Cells[row, 8].Value = length;
                        sheet2.Cells[row, 9].Value = "1";
                        if (doc.GetElement(elemId.Key).LookupParameter("ADSK_Позиция") != null) sheet2.Cells[row, 10].Value = doc.GetElement(elemId.Key).LookupParameter("ADSK_Позиция").AsValueString();
                        if (doc.GetElement(elemId.Key).LookupParameter("ADSK_Наименование") != null) sheet2.Cells[row, 11].Value = doc.GetElement(elemId.Key).LookupParameter("ADSK_Наименование").AsValueString();
                        if (doc.GetElement(elemId.Key).LookupParameter("ADSK_Марка") != null) sheet2.Cells[row, 12].Value = doc.GetElement(elemId.Key).LookupParameter("ADSK_Марка").AsValueString();
                        if (doc.GetElement(elemId.Key).LookupParameter("ADSK_Код изделия") != null) sheet2.Cells[row, 13].Value = doc.GetElement(elemId.Key).LookupParameter("ADSK_Код изделия").AsValueString();
                        if (doc.GetElement(elemId.Key).LookupParameter("ADSK_Завод-изготовитель") != null) sheet2.Cells[row, 14].Value = doc.GetElement(elemId.Key).LookupParameter("ADSK_Завод-изготовитель").AsValueString();
                        if (doc.GetElement(elemId.Key).LookupParameter("ADSK_Единица измерения") != null) sheet2.Cells[row, 15].Value = doc.GetElement(elemId.Key).LookupParameter("ADSK_Единица измерения").AsValueString();
                        if (doc.GetElement(elemId.Key).LookupParameter("ADSK_количество") != null) sheet2.Cells[row, 16].Value = doc.GetElement(elemId.Key).LookupParameter("ADSK_количество").AsValueString();
                        if (doc.GetElement(elemId.Key).LookupParameter("ADSK_Масса_Текст") != null) sheet2.Cells[row, 17].Value = doc.GetElement(elemId.Key).LookupParameter("ADSK_Масса_Текст").AsValueString();
                        if (doc.GetElement(elemId.Key).LookupParameter("ADSK_Масса") != null) sheet2.Cells[row, 18].Value = doc.GetElement(elemId.Key).LookupParameter("ADSK_Масса").AsValueString();
                        if (doc.GetElement(elemId.Key).LookupParameter("LVL_Учитывать в спецификации_Текст") != null) sheet2.Cells[row, 19].Value = doc.GetElement(elemId.Key).LookupParameter("LVL_Учитывать в спецификации_Текст").AsValueString();
                        if (doc.GetElement(doc.GetElement(elemId.Key).GetTypeId()).LookupParameter("Имя семейства") != null) sheet2.Cells[row, 20].Value = doc.GetElement(doc.GetElement(elemId.Key).GetTypeId()).LookupParameter("Имя семейства").AsValueString();
                        if (doc.GetElement(doc.GetElement(elemId.Key).GetTypeId()).LookupParameter("Имя типа") != null) sheet2.Cells[row, 21].Value = doc.GetElement(doc.GetElement(elemId.Key).GetTypeId()).LookupParameter("Имя типа").AsValueString();
                        
                        
                        if (doc.GetElement(elemId.Key).LookupParameter("Рабочий набор") != null)
                            sheet2.Cells[row, 22].Value = doc.GetElement(elemId.Key).LookupParameter("Рабочий набор").AsValueString();
                        else if (doc.GetElement(doc.GetElement(elemId.Key).GetTypeId()).LookupParameter("Рабочий набор") != null)
                            sheet2.Cells[row, 22].Value = doc.GetElement(doc.GetElement(elemId.Key).GetTypeId()).LookupParameter("Рабочий набор").AsValueString();

                        foreach (var param in Usable_params_In_Specs)
                        {
                            if (doc.GetElement(elemId.Key).LookupParameter(param) != null)
                                sheet2.Cells[row, Col].Value = doc.GetElement(elemId.Key).LookupParameter(param).AsValueString();
                            else if (doc.GetElement(doc.GetElement(elemId.Key).GetTypeId()).LookupParameter(param) != null)
                                sheet2.Cells[row, Col].Value = doc.GetElement(doc.GetElement(elemId.Key).GetTypeId()).LookupParameter(param).AsValueString();
                            Col++;
                        }


                        row++;
                    }
                    sheet2.Cells[row, 1].Value = checking_Specs_2;
                    row++;
                    sheet2.Cells[row, 1].Value = checking_Navis_2;
                }


                ExcelWorksheet sheet3 = package.Workbook.Worksheets.Add("Проверка дубликатов в СО");
                string checking_3 = "";
                if (checkDuplicatesInSpecs.Count() == 0) sheet3.Cells[1, 1].Value = "Ошибки нет. Дубликаты отсутствуют в спецификациях!";
                else
                {
                    row = 1;
                    sheet3.Cells[row, 1].Value = "Тип ошибки";
                    sheet3.Cells[row, 2].Value = "ID";
                    //row++;
                    sheet3.Cells[row, 3].Value = "Категория";
                    sheet3.Cells[row, 4].Value = "Код по классификатору";
                    sheet3.Cells[row, 5].Value = "Описание по классификатору";
                    sheet3.Cells[row, 6].Value = "Наименование листа";
                    sheet3.Cells[row, 7].Value = "Наименование вида";
                    sheet3.Cells[row, 8].Value = "Объем, м3";
                    sheet3.Cells[row, 9].Value = "Площадь, м2";
                    sheet3.Cells[row, 10].Value = "Длина, м";
                    sheet3.Cells[row, 11].Value = "Количество";
                    sheet3.Cells[row, 12].Value = "ADSK_Позиция";
                    sheet3.Cells[row, 13].Value = "ADSK_Наименование";
                    sheet3.Cells[row, 14].Value = "ADSK_Марка";
                    sheet3.Cells[row, 15].Value = "ADSK_Код изделия";
                    sheet3.Cells[row, 16].Value = "ADSK_Завод-изготовитель";
                    sheet3.Cells[row, 17].Value = "ADSK_Единица измерения";
                    sheet3.Cells[row, 18].Value = "ADSK_количество";
                    sheet3.Cells[row, 19].Value = "ADSK_Масса_Текст";
                    sheet3.Cells[row, 20].Value = "ADSK_Масса";
                    sheet3.Cells[row, 21].Value = "LVL_Учитывать в спецификации_Текст";
                    sheet3.Cells[row, 22].Value = "Имя семейства";
                    sheet3.Cells[row, 23].Value = "Имя типоразмера";
                    sheet3.Cells[row, 24].Value = "Рабочий набор";
                    //sheet3.Cells[row, 1].Value = "Ошибка! В ведомостях и спецификациях отображены дубликаты!";
                    row++;
                    foreach (var elemId in checkDuplicatesInSpecs)
                    {
                        checking_3 += elemId.Key.IntegerValue.ToString() + ";";
                        string volume = "";// объем
                        if (doc.GetElement(elemId.Key).LookupParameter("Объем") != null)
                        {

                            double volume_d = doc.GetElement(elemId.Key).LookupParameter("Объем").AsDouble();
                            double VolumeM3 = Math.Round(UnitUtils.ConvertFromInternalUnits(volume_d, UnitTypeId.CubicMeters), 4);
                            volume = VolumeM3.ToString();

                        }
                        string square = ""; // площадь
                        if (doc.GetElement(elemId.Key).LookupParameter("Площадь") != null)
                        {
                            double square_d = doc.GetElement(elemId.Key).LookupParameter("Площадь").AsDouble();
                            double squareM2 = Math.Round(UnitUtils.ConvertFromInternalUnits(square_d, UnitTypeId.SquareMeters), 4);
                            square = squareM2.ToString();
                        }
                        string length = ""; // длина
                        if (doc.GetElement(elemId.Key).LookupParameter("Длина") != null)
                        {
                            double length_d = doc.GetElement(elemId.Key).LookupParameter("Длина").AsDouble();
                            double lengthM = Math.Round(UnitUtils.ConvertFromInternalUnits(length_d, UnitTypeId.Meters), 4);
                            length = lengthM.ToString();
                        }

                        foreach (var items in elemId.Value)
                        {
                            sheet3.Cells[row, 1].Value = "Ошибка! В спецификациях есть дубликаты данного элемента!";
                            sheet3.Cells[row, 2].Value = elemId.Key.ToString();
                            sheet3.Cells[row, 3].Value = items.Item1;
                            sheet3.Cells[row, 4].Value = items.Item2;
                            sheet3.Cells[row, 5].Value = items.Item3;
                            sheet3.Cells[row, 6].Value = items.Item4;
                            sheet3.Cells[row, 7].Value = items.Item5;
                            sheet3.Cells[row, 8].Value = volume;
                            sheet3.Cells[row, 9].Value = square;
                            sheet3.Cells[row, 10].Value = length;
                            sheet3.Cells[row, 11].Value = "1";
                            if (doc.GetElement(elemId.Key).LookupParameter("ADSK_Позиция") != null) sheet3.Cells[row, 12].Value = doc.GetElement(elemId.Key).LookupParameter("ADSK_Позиция").AsValueString();
                            if (doc.GetElement(elemId.Key).LookupParameter("ADSK_Наименование") != null) sheet3.Cells[row, 13].Value = doc.GetElement(elemId.Key).LookupParameter("ADSK_Наименование").AsValueString();
                            if (doc.GetElement(elemId.Key).LookupParameter("ADSK_Марка") != null) sheet3.Cells[row, 14].Value = doc.GetElement(elemId.Key).LookupParameter("ADSK_Марка").AsValueString();
                            if (doc.GetElement(elemId.Key).LookupParameter("ADSK_Код изделия") != null) sheet3.Cells[row, 15].Value = doc.GetElement(elemId.Key).LookupParameter("ADSK_Код изделия").AsValueString();
                            if (doc.GetElement(elemId.Key).LookupParameter("ADSK_Завод-изготовитель") != null) sheet3.Cells[row, 16].Value = doc.GetElement(elemId.Key).LookupParameter("ADSK_Завод-изготовитель").AsValueString();
                            if (doc.GetElement(elemId.Key).LookupParameter("ADSK_Единица измерения") != null) sheet3.Cells[row, 17].Value = doc.GetElement(elemId.Key).LookupParameter("ADSK_Единица измерения").AsValueString();
                            if (doc.GetElement(elemId.Key).LookupParameter("ADSK_количество") != null) sheet3.Cells[row, 18].Value = doc.GetElement(elemId.Key).LookupParameter("ADSK_количество").AsValueString();
                            if (doc.GetElement(elemId.Key).LookupParameter("ADSK_Масса_Текст") != null) sheet3.Cells[row, 19].Value = doc.GetElement(elemId.Key).LookupParameter("ADSK_Масса_Текст").AsValueString();
                            if (doc.GetElement(elemId.Key).LookupParameter("ADSK_Масса") != null) sheet3.Cells[row, 20].Value = doc.GetElement(elemId.Key).LookupParameter("ADSK_Масса").AsValueString();
                            if (doc.GetElement(elemId.Key).LookupParameter("LVL_Учитывать в спецификации_Текст") != null) sheet3.Cells[row, 21].Value = doc.GetElement(elemId.Key).LookupParameter("LVL_Учитывать в спецификации_Текст").AsValueString();
                            if (doc.GetElement(doc.GetElement(elemId.Key).GetTypeId()).LookupParameter("Имя семейства") != null) sheet3.Cells[row, 22].Value = doc.GetElement(doc.GetElement(elemId.Key).GetTypeId()).LookupParameter("Имя семейства").AsValueString();
                            if (doc.GetElement(doc.GetElement(elemId.Key).GetTypeId()).LookupParameter("Имя типа") != null) sheet3.Cells[row, 23].Value = doc.GetElement(doc.GetElement(elemId.Key).GetTypeId()).LookupParameter("Имя типа").AsValueString();
                            
                            
                            if (doc.GetElement(elemId.Key).LookupParameter("Рабочий набор") != null)
                                sheet3.Cells[row, 24].Value = doc.GetElement(elemId.Key).LookupParameter("Рабочий набор").AsValueString();
                            else if (doc.GetElement(doc.GetElement(elemId.Key).GetTypeId()).LookupParameter("Рабочий набор") != null)
                                sheet3.Cells[row, 24].Value = doc.GetElement(doc.GetElement(elemId.Key).GetTypeId()).LookupParameter("Рабочий набор").AsValueString();


                            row++;
                        }

                    }
                    sheet3.Cells[row, 1].Value = checking_3;
                }

                ExcelWorksheet sheet4 = package.Workbook.Worksheets.Add("Проверка листов и СО");
                string checking_4_Specs = "";
                string checking_4_Views = "";
                if (checkelems_Views_Specs_spec.Count() == 0 && checkelems_Views_Specs_view.Count() == 0) sheet4.Cells[1, 1].Value = "Ошибки нет. Все элементы в спецификациях есть на листах.";
                else
                {
                    row = 1;
                    sheet4.Cells[row, 1].Value = "Тип ошибки";
                    sheet4.Cells[row, 2].Value = "ID";
                    sheet4.Cells[row, 3].Value = "Категория";
                    sheet4.Cells[row, 4].Value = "Код по классификатору";
                    sheet4.Cells[row, 5].Value = "Описание по классификатору";
                    sheet4.Cells[row, 6].Value = "Наименование листа";
                    sheet4.Cells[row, 7].Value = "Наименование вида";
                    sheet4.Cells[row, 8].Value = "Объем, м3";
                    sheet4.Cells[row, 9].Value = "Площадь, м2";
                    sheet4.Cells[row, 10].Value = "Длина, м";
                    sheet4.Cells[row, 11].Value = "Количество";
                    sheet4.Cells[row, 12].Value = "ADSK_Позиция";
                    sheet4.Cells[row, 13].Value = "ADSK_Наименование";
                    sheet4.Cells[row, 14].Value = "ADSK_Марка";
                    sheet4.Cells[row, 15].Value = "ADSK_Код изделия";
                    sheet4.Cells[row, 16].Value = "ADSK_Завод-изготовитель";
                    sheet4.Cells[row, 17].Value = "ADSK_Единица измерения";
                    sheet4.Cells[row, 18].Value = "ADSK_количество";
                    sheet4.Cells[row, 19].Value = "ADSK_Масса_Текст";
                    sheet4.Cells[row, 20].Value = "ADSK_Масса";
                    sheet4.Cells[row, 21].Value = "LVL_Учитывать в спецификации_Текст";
                    sheet4.Cells[row, 22].Value = "Имя семейства";
                    sheet4.Cells[row, 23].Value = "Имя типа";
                    sheet4.Cells[row, 24].Value = "Рабочий набор";
                    row++;
                    foreach (var elemId in checkelems_Views_Specs_spec)
                    {
                        checking_4_Specs += elemId.Key.IntegerValue.ToString() + ";";
                        string volume = "";// объем
                        if (doc.GetElement(elemId.Key).LookupParameter("Объем") != null)
                        {

                            double volume_d = doc.GetElement(elemId.Key).LookupParameter("Объем").AsDouble();
                            double VolumeM3 = Math.Round(UnitUtils.ConvertFromInternalUnits(volume_d, UnitTypeId.CubicMeters), 4);
                            volume = VolumeM3.ToString();

                        }
                        string square = ""; // площадь
                        if (doc.GetElement(elemId.Key).LookupParameter("Площадь") != null)
                        {
                            double square_d = doc.GetElement(elemId.Key).LookupParameter("Площадь").AsDouble();
                            double squareM2 = Math.Round(UnitUtils.ConvertFromInternalUnits(square_d, UnitTypeId.SquareMeters), 4);
                            square = squareM2.ToString();
                        }
                        string length = ""; // длина
                        if (doc.GetElement(elemId.Key).LookupParameter("Длина") != null)
                        {
                            double length_d = doc.GetElement(elemId.Key).LookupParameter("Длина").AsDouble();
                            double lengthM = Math.Round(UnitUtils.ConvertFromInternalUnits(length_d, UnitTypeId.Meters), 4);
                            length = lengthM.ToString();
                        }





                        foreach (var items in elemId.Value)
                        {
                            sheet4.Cells[row, 1].Value = "Ошибка! Элемент есть в спецификациях, но нет на листах.";
                            sheet4.Cells[row, 2].Value = elemId.Key.ToString();
                            sheet4.Cells[row, 3].Value = items.Item1;
                            sheet4.Cells[row, 4].Value = items.Item2;
                            sheet4.Cells[row, 5].Value = items.Item3;
                            sheet4.Cells[row, 6].Value = items.Item4;
                            sheet4.Cells[row, 7].Value = items.Item5;
                            sheet4.Cells[row, 8].Value = volume;
                            sheet4.Cells[row, 9].Value = square;
                            sheet4.Cells[row, 10].Value = length;
                            sheet4.Cells[row, 11].Value = "1";
                            if (doc.GetElement(elemId.Key).LookupParameter("ADSK_Позиция") != null) sheet4.Cells[row, 12].Value = doc.GetElement(elemId.Key).LookupParameter("ADSK_Позиция").AsValueString();
                            if (doc.GetElement(elemId.Key).LookupParameter("ADSK_Наименование") != null) sheet4.Cells[row, 13].Value = doc.GetElement(elemId.Key).LookupParameter("ADSK_Наименование").AsValueString();
                            if (doc.GetElement(elemId.Key).LookupParameter("ADSK_Марка") != null) sheet4.Cells[row, 14].Value = doc.GetElement(elemId.Key).LookupParameter("ADSK_Марка").AsValueString();
                            if (doc.GetElement(elemId.Key).LookupParameter("ADSK_Код изделия") != null) sheet4.Cells[row, 15].Value = doc.GetElement(elemId.Key).LookupParameter("ADSK_Код изделия").AsValueString();
                            if (doc.GetElement(elemId.Key).LookupParameter("ADSK_Завод-изготовитель") != null) sheet4.Cells[row, 16].Value = doc.GetElement(elemId.Key).LookupParameter("ADSK_Завод-изготовитель").AsValueString();
                            if (doc.GetElement(elemId.Key).LookupParameter("ADSK_Единица измерения") != null) sheet4.Cells[row, 17].Value = doc.GetElement(elemId.Key).LookupParameter("ADSK_Единица измерения").AsValueString();
                            if (doc.GetElement(elemId.Key).LookupParameter("ADSK_количество") != null) sheet4.Cells[row, 18].Value = doc.GetElement(elemId.Key).LookupParameter("ADSK_количество").AsValueString();
                            if (doc.GetElement(elemId.Key).LookupParameter("ADSK_Масса_Текст") != null) sheet4.Cells[row, 19].Value = doc.GetElement(elemId.Key).LookupParameter("ADSK_Масса_Текст").AsValueString();
                            if (doc.GetElement(elemId.Key).LookupParameter("ADSK_Масса") != null) sheet4.Cells[row, 20].Value = doc.GetElement(elemId.Key).LookupParameter("ADSK_Масса").AsValueString();
                            if (doc.GetElement(elemId.Key).LookupParameter("LVL_Учитывать в спецификации_Текст") != null) sheet4.Cells[row, 21].Value = doc.GetElement(elemId.Key).LookupParameter("LVL_Учитывать в спецификации_Текст").AsValueString();
                            if (doc.GetElement(doc.GetElement(elemId.Key).GetTypeId()).LookupParameter("Имя семейства") != null) sheet4.Cells[row, 22].Value = doc.GetElement(doc.GetElement(elemId.Key).GetTypeId()).LookupParameter("Имя семейства").AsValueString();
                            if (doc.GetElement(doc.GetElement(elemId.Key).GetTypeId()).LookupParameter("Имя типа") != null) sheet4.Cells[row, 23].Value = doc.GetElement(doc.GetElement(elemId.Key).GetTypeId()).LookupParameter("Имя типа").AsValueString();
                            


                            if (doc.GetElement(elemId.Key).LookupParameter("Рабочий набор") != null)
                                sheet4.Cells[row, 24].Value = doc.GetElement(elemId.Key).LookupParameter("Рабочий набор").AsValueString();
                            else if (doc.GetElement(doc.GetElement(elemId.Key).GetTypeId()).LookupParameter("Рабочий набор") != null)
                                sheet4.Cells[row, 24].Value = doc.GetElement(doc.GetElement(elemId.Key).GetTypeId()).LookupParameter("Рабочий набор").AsValueString();

                            row++;
                        }
                    }

                    foreach (var elemId in checkelems_Views_Specs_view)
                    {
                        checking_4_Views += elemId.Key.IntegerValue.ToString() + ";";
                        string volume = "";// объем
                        if (doc.GetElement(elemId.Key).LookupParameter("Объем") != null)
                        {

                            double volume_d = doc.GetElement(elemId.Key).LookupParameter("Объем").AsDouble();
                            double VolumeM3 = Math.Round(UnitUtils.ConvertFromInternalUnits(volume_d, UnitTypeId.CubicMeters), 4);
                            volume = VolumeM3.ToString();

                        }
                        string square = ""; // площадь
                        if (doc.GetElement(elemId.Key).LookupParameter("Площадь") != null)
                        {
                            double square_d = doc.GetElement(elemId.Key).LookupParameter("Площадь").AsDouble();
                            double squareM2 = Math.Round(UnitUtils.ConvertFromInternalUnits(square_d, UnitTypeId.SquareMeters), 4);
                            square = squareM2.ToString();
                        }
                        string length = ""; // длина
                        if (doc.GetElement(elemId.Key).LookupParameter("Длина") != null)
                        {
                            double length_d = doc.GetElement(elemId.Key).LookupParameter("Длина").AsDouble();
                            double lengthM = Math.Round(UnitUtils.ConvertFromInternalUnits(length_d, UnitTypeId.Meters), 4);
                            length = lengthM.ToString();
                        }



                        foreach (var items in elemId.Value)
                        {
                            sheet4.Cells[row, 1].Value = "Ошибка! Элемент есть на листах, но нет в спецификациях.";
                            sheet4.Cells[row, 2].Value = elemId.Key.ToString();
                            sheet4.Cells[row, 3].Value = items.Item1;
                            sheet4.Cells[row, 4].Value = items.Item2;
                            sheet4.Cells[row, 5].Value = items.Item3;
                            sheet4.Cells[row, 6].Value = items.Item4;
                            sheet4.Cells[row, 7].Value = items.Item5;
                            sheet4.Cells[row, 8].Value = volume;
                            sheet4.Cells[row, 9].Value = square;
                            sheet4.Cells[row, 10].Value = length;
                            sheet4.Cells[row, 11].Value = "1";
                            if (doc.GetElement(elemId.Key).LookupParameter("ADSK_Позиция") != null) sheet4.Cells[row, 12].Value = doc.GetElement(elemId.Key).LookupParameter("ADSK_Позиция").AsValueString();
                            if (doc.GetElement(elemId.Key).LookupParameter("ADSK_Наименование") != null) sheet4.Cells[row, 13].Value = doc.GetElement(elemId.Key).LookupParameter("ADSK_Наименование").AsValueString();
                            if (doc.GetElement(elemId.Key).LookupParameter("ADSK_Марка") != null) sheet4.Cells[row, 14].Value = doc.GetElement(elemId.Key).LookupParameter("ADSK_Марка").AsValueString();
                            if (doc.GetElement(elemId.Key).LookupParameter("ADSK_Код изделия") != null) sheet4.Cells[row, 15].Value = doc.GetElement(elemId.Key).LookupParameter("ADSK_Код изделия").AsValueString();
                            if (doc.GetElement(elemId.Key).LookupParameter("ADSK_Завод-изготовитель") != null) sheet4.Cells[row, 16].Value = doc.GetElement(elemId.Key).LookupParameter("ADSK_Завод-изготовитель").AsValueString();
                            if (doc.GetElement(elemId.Key).LookupParameter("ADSK_Единица измерения") != null) sheet4.Cells[row, 17].Value = doc.GetElement(elemId.Key).LookupParameter("ADSK_Единица измерения").AsValueString();
                            if (doc.GetElement(elemId.Key).LookupParameter("ADSK_количество") != null) sheet4.Cells[row, 18].Value = doc.GetElement(elemId.Key).LookupParameter("ADSK_количество").AsValueString();
                            if (doc.GetElement(elemId.Key).LookupParameter("ADSK_Масса_Текст") != null) sheet4.Cells[row, 19].Value = doc.GetElement(elemId.Key).LookupParameter("ADSK_Масса_Текст").AsValueString();
                            if (doc.GetElement(elemId.Key).LookupParameter("ADSK_Масса") != null) sheet4.Cells[row, 20].Value = doc.GetElement(elemId.Key).LookupParameter("ADSK_Масса").AsValueString();
                            if (doc.GetElement(elemId.Key).LookupParameter("LVL_Учитывать в спецификации_Текст") != null) sheet4.Cells[row, 21].Value = doc.GetElement(elemId.Key).LookupParameter("LVL_Учитывать в спецификации_Текст").AsValueString();
                            if (doc.GetElement(doc.GetElement(elemId.Key).GetTypeId()).LookupParameter("Имя семейства") != null) sheet4.Cells[row, 22].Value = doc.GetElement(doc.GetElement(elemId.Key).GetTypeId()).LookupParameter("Имя семейства").AsValueString();
                            if (doc.GetElement(doc.GetElement(elemId.Key).GetTypeId()).LookupParameter("Имя типа") != null) sheet4.Cells[row, 23].Value = doc.GetElement(doc.GetElement(elemId.Key).GetTypeId()).LookupParameter("Имя типа").AsValueString();


                            if (doc.GetElement(elemId.Key).LookupParameter("Рабочий набор") != null)
                                sheet4.Cells[row, 24].Value = doc.GetElement(elemId.Key).LookupParameter("Рабочий набор").AsValueString();
                            else if (doc.GetElement(doc.GetElement(elemId.Key).GetTypeId()).LookupParameter("Рабочий набор") != null)
                                sheet4.Cells[row, 24].Value = doc.GetElement(doc.GetElement(elemId.Key).GetTypeId()).LookupParameter("Рабочий набор").AsValueString();

                            row++;
                        }
                    }
                    sheet4.Cells[row, 1].Value = checking_4_Specs;
                    row++;
                    sheet4.Cells[row, 1].Value = checking_4_Views;
                }

                package.SaveAs(new FileInfo(filePath));

            }

            TaskDialog.Show("Экспорт", $"Файл сохранён:\n{filePath}");

            return Result.Succeeded;
            #endregion
        }
        




        /*-----------------------------------------------------------------------------------------------------------------------------------------------------------------*/
        /*-----------------------------------------------------------------------------------------------------------------------------------------------------------------*/
        /*-----------------------------------------------------------------------------------------------------------------------------------------------------------------*/
        private HashSet<ElementId> GetElems_CheckingViews_Navis(
            Dictionary<ElementId, HashSet<(string, string, string, string, string)>> elems,
            HashSet<ElementId> elemsOfViewNavis, Document doc)
        {
            var my_elems = new Dictionary<ElementId, HashSet<(string, string, string, string, string)>>(elems);
            var my_elems_Navis = new HashSet<ElementId>(elemsOfViewNavis);


            foreach(var elemId in my_elems)
            {
                Element elem = doc.GetElement(elemId.Key);
                var elemtype = doc.GetElement(elem.GetTypeId());

                if (my_elems_Navis.Contains(elemId.Key)) my_elems_Navis.Remove(elemId.Key);
            }

            return my_elems_Navis;
        }

        private Dictionary<ElementId, HashSet<(string, string, string, string, string)>> GetElems_CheckingNavis_Views(
            Dictionary<ElementId, HashSet<(string, string, string, string, string)>> elems,
            HashSet<ElementId> elemsOfViewNavis, Document doc)
        {
            var my_elems = new Dictionary<ElementId, HashSet<(string, string, string, string, string)>>(elems);
            var my_elems_Navis = new HashSet<ElementId>(elemsOfViewNavis);


            foreach (var elemId in my_elems_Navis)
            {
                Element elem = doc.GetElement(elemId);
                var elemtype = doc.GetElement(elem.GetTypeId());

                if (my_elems.ContainsKey(elemId)) my_elems.Remove(elemId);
            }

            return my_elems;
        }
        private HashSet<ElementId> GetElems_CheckingSpecs_Navis(
            Dictionary<ElementId, HashSet<(string, string, string, string, string)>> elems,
            HashSet<ElementId> elemsOfViewNavis, Document doc)
        {
            var my_elems = new Dictionary<ElementId, HashSet<(string, string, string, string, string)>>(elems);
            var my_elems_Navis = new HashSet<ElementId>(elemsOfViewNavis);
            
            foreach (var elemId in my_elems)
            {
                
                //if (elemId.Key.IntegerValue == 4974451) TaskDialog.Show("LOL", "СО \n" + doc.GetElement(elemId.Key).Category.Name + "\n" + doc.GetElement(elemId.Key).LookupParameter("ADSK_Наименование").AsString());
                Element elem = doc.GetElement(elemId.Key);
                var elemtype = doc.GetElement(elem.GetTypeId());
                if (my_elems_Navis.Contains(elemId.Key)) my_elems_Navis.Remove(elemId.Key);
                //if (elemId.Key.IntegerValue == 4974451)
                //{
                //    TaskDialog.Show("LOL", "СО \n" + doc.GetElement(elemId.Key).Category.Name + "\n" + doc.GetElement(elemId.Key).LookupParameter("ADSK_Наименование").AsString());
                //    if (my_elems_Navis.Contains(elemId.Key)) TaskDialog.Show("LOL", "Данный элемент не удален");
                //    else TaskDialog.Show("LOL", "Удален");
                //}
            }

            return my_elems_Navis;
        }
        private Dictionary<ElementId, HashSet<(string, string, string, string, string)>> GetElems_CheckingNavis_Specs(
            Dictionary<ElementId, HashSet<(string, string, string, string, string)>> elems,
            HashSet<ElementId> elemsOfViewNavis, Document doc)
        {
            var my_elems = new Dictionary<ElementId, HashSet<(string, string, string, string, string)>>(elems);
            var my_elems_Navis = new HashSet<ElementId>(elemsOfViewNavis);


            foreach (var elemId in my_elems_Navis)
            {
                Element elem = doc.GetElement(elemId);
                var elemtype = doc.GetElement(elem.GetTypeId());

                if (my_elems.ContainsKey(elemId)) my_elems.Remove(elemId);
            }

            return my_elems;
        }

        private Dictionary<ElementId, HashSet<(string, string, string, string, string)>> GetDublicate_Elems_In_Specs(
            Dictionary<ElementId, HashSet<(string, string, string, string, string)>> elemsInSpecs)
        {
            var my_elemsInSpecs = new Dictionary<ElementId, HashSet<(string, string, string, string, string)>>();

            foreach(var elemid in elemsInSpecs) // смотри каждый Id элемента 
            {
                if (elemid.Value.Count > 1) // если количество значений у ключа по ID больше 1,
                {
                    var collection_Viewsname = new HashSet<string>();
                    foreach (var items in elemid.Value)
                    {
                        collection_Viewsname.Add(items.Item5);
                    }

                    foreach (var items in elemid.Value) // смотрим значения по определнному ID
                    {
                        if (collection_Viewsname.Count() < 2) break;
                        else
                        {
                            if (!my_elemsInSpecs.ContainsKey(elemid.Key)) my_elemsInSpecs.Add(elemid.Key, new HashSet<(string, string, string, string, string)>());
                            my_elemsInSpecs[elemid.Key].Add(items);
                        }
                        //my_elemsInSpecs.Add()
                    }
                }
            }

            return my_elemsInSpecs;
        }

        private Dictionary<ElementId, HashSet<(string, string, string, string, string)>> GetElems_Checking_Views_Specs(
             Dictionary<ElementId, HashSet<(string, string, string, string, string)>> elemsInViews,
             Dictionary<ElementId, HashSet<(string, string, string, string, string)>> elemsInSpecs, bool lol, Document doc)
        {
            var checkelems = new Dictionary<ElementId, HashSet<(string, string, string, string, string)>>();

            if (lol) { // если истина, то смотрим в спецификациях
                       // Есть в спецификации, но нет на виде
                foreach (var elemid in elemsInSpecs) // смотрим каждый ID в спецификациях
                {

                    if (!elemsInViews.ContainsKey(elemid.Key)) // Если id в спецификации нет на виде
                    {
                        foreach (var items in elemid.Value) // смотрим значения данного ID
                        {
                            if (!checkelems.ContainsKey(elemid.Key)) checkelems.Add(elemid.Key, new HashSet<(string, string, string, string, string)>());
                            checkelems[elemid.Key].Add(items);
                        }
                    }
                }
            }
            else
            {
                foreach (var elemid in elemsInViews) // смотрим каждый ID на видах
                {

                    if (!elemsInSpecs.ContainsKey(elemid.Key)) // Если id на виде нет в спецификциях
                    {
                        foreach (var items in elemid.Value) // смотрим значения данного ID
                        {
                            if(items.Item1.Contains("Соединительные детали")) continue;
                            if (!checkelems.ContainsKey(elemid.Key)) checkelems.Add(elemid.Key, new HashSet<(string, string, string, string, string)>());
                            checkelems[elemid.Key].Add(items);
                        }
                    }
                }
            }


            return checkelems;
        }


        private List<Element> ExecutedAnnotations(Document doc , ElementId viewid, bool fitting) // fitting - true считываем фиттингм, иначе нет
        {

            var excludedCategoryTypes = new List<CategoryType>
            {
                CategoryType.Annotation,
                CategoryType.Internal
            };
            var baseExcludedCategories = new List<BuiltInCategory>
            {
                BuiltInCategory.OST_Lines,
                BuiltInCategory.OST_RasterImages,
                BuiltInCategory.OST_DetailComponents,
                BuiltInCategory.OST_Cameras,
                BuiltInCategory.OST_Camera_Lines
            };
            if (!fitting)
            {
                baseExcludedCategories.Add(BuiltInCategory.OST_PipeFitting);
                baseExcludedCategories.Add(BuiltInCategory.OST_DuctFitting);
            }

            return new FilteredElementCollector(doc, viewid).WhereElementIsNotElementType()
                    .Where(x =>
                        x.Category != null
                        && !excludedCategoryTypes.Contains(x.Category.CategoryType) // Исключаем по типу категории
                        //&& !excludedCategories.Contains(x.Category.Name) // Исключаем категории из TreeView
                        && !baseExcludedCategories.Contains((BuiltInCategory)x.Category.Id.IntegerValue) // Исключаем линии
                    )
                    .ToList();
        }

        
        // получение уникальных элементов из планов, разрезов, видов и фрагментов
        private HashSet<ElementId> GetUniqueElemsfromViews(Document doc, Dictionary<ViewSheet, HashSet<ElementId>> viewsInSheets, bool fitting) 
        {
            // Получить все элементы, видимые на данном виде
            Dictionary<ViewSheet, Dictionary<Autodesk.Revit.DB.View, List<Element>>> elemsInViewsInSheets = new Dictionary<ViewSheet, Dictionary<Autodesk.Revit.DB.View, List<Element>>>();

            foreach (var sheet in viewsInSheets)
            {
                elemsInViewsInSheets.Add(sheet.Key, new Dictionary<Autodesk.Revit.DB.View, List<Element>>());
                foreach (var viewId in sheet.Value)
                {
                    Autodesk.Revit.DB.View view = doc.GetElement(viewId) as Autodesk.Revit.DB.View;
                    if (view is View3D || view is ViewPlan || view is ViewSection) // 3d-вид || план этажа или фрагмент || разрез
                    {
                        var elems = new List<Element>();
                        if(fitting) elems = ExecutedAnnotations(doc, view.Id, true);
                        else elems = ExecutedAnnotations(doc, view.Id, false);
                        /*foreach (var elem in elems) { 
                            if(elem.Id.IntegerValue == 2305689)
                            {
                                TaskDialog.Show("LOL", elem.Id.ToString() + " " + view.Title);
                            }
                        }*/
                        elemsInViewsInSheets[sheet.Key].Add((Autodesk.Revit.DB.View)doc.GetElement(view.Id), new List<Element>(elems)); // добавляем вид
                    }
                }
            }

            HashSet<ElementId> uniqueElemsId = new HashSet<ElementId>(); // список хранения уникальных элементов
            foreach (var sheet in elemsInViewsInSheets)
            {
                foreach (var view in sheet.Value)
                {
                    foreach (var elem in view.Value)
                    {
                        uniqueElemsId.Add(elem.Id);
                    }
                }
            }


            return uniqueElemsId;
        }

        // получение элементов из спецификаций
        private Dictionary<ElementId, HashSet<ElementId>> GetElemsFromSpec(Document doc, Dictionary<ViewSheet, HashSet<ElementId>> specInSheets)
        {
            //List<ElementId> elemsIds_spec = new List<ElementId>();
            Dictionary<ElementId, HashSet < ElementId >> elemsId_In_Spec =  new Dictionary<ElementId, HashSet<ElementId>>(); // словарь хранения ID элементов в спецификации

            foreach (var sheet in specInSheets) // смотрим каждый лист
            {
                foreach (var specid in sheet.Value) // смотрим каждую спецификацию
                {
                    var spec_view = doc.GetElement(specid) as ScheduleSheetInstance;
                    var spec_view_id = spec_view.ScheduleId;
                    var elemsids = new FilteredElementCollector(doc, spec_view_id).WhereElementIsNotElementType().ToElementIds().ToHashSet(); // получаем элементы внутри спецификации
                    if (!elemsId_In_Spec.ContainsKey(specid)) elemsId_In_Spec.Add(specid, new HashSet<ElementId>(elemsids));
                    //elemsId_In_Spec[specid].Add(elemsids);
                    /*foreach (var id in elemsids)
                    {
                        elemsId_In_Spec[specid].Add(id);
                    }*/
                }
            }


            return elemsId_In_Spec;
        }

        private void Get_Views_Schedules_In_Sheets(Document doc)
        {
            var viewsInsheet_ = View_Categories.viewsInsheet; // получаем листы и виды, принадлежащие определенному виду
            var viewsInsheet = new Dictionary<ElementId, HashSet<ElementId>>(); // сохраняем только виды, без спецификаций
            var schedulesInSheet = new Dictionary<ElementId, HashSet<ElementId>>(); // сохраняем только спецификации

            // Добавляем только виды, которые не относятся к спецификациям
            foreach (var sheetId in viewsInsheet_)
            {
                //if(!viewsInsheet.ContainsKey(sheetId.Key)) 
                foreach (var viewId in sheetId.Value)
                {
                    if (doc.GetElement(viewId) is ViewSchedule)
                    {
                        if (!schedulesInSheet.ContainsKey(sheetId.Key)) schedulesInSheet.Add(sheetId.Key, new HashSet<ElementId>());
                        schedulesInSheet[sheetId.Key].Add(viewId);
                    }
                    else
                    {
                        if (!viewsInsheet.ContainsKey(sheetId.Key)) viewsInsheet.Add(sheetId.Key, new HashSet<ElementId>());
                        viewsInsheet[sheetId.Key].Add(viewId);
                    }
                }
            }

            viewsInSheets_ = viewsInsheet;
            SchedulesInSheets_ = schedulesInSheet;


        }

        private void ChechViewsInSheetsWithNavis(Document doc)
        {

            IList<ElementFilter> cat_filter = new List<ElementFilter>(); // создаем фильтр для хранения выбранных категорий 
            IList<ElementFilter> cat_code = new List<ElementFilter>(); // создаем фильтр для хранения выбранных кодов по классификатору 

            foreach (var my_category in View_Categories.selected_categories) 
            {
                ElementCategoryFilter filter_cat = new ElementCategoryFilter(my_category.Key);
                cat_filter.Add(filter_cat);
            }

            LogicalOrFilter logical_or_category = new LogicalOrFilter(cat_filter);



            Autodesk.Revit.DB.View viewNavis = null;
            try
            {
                viewNavis = new FilteredElementCollector(doc).OfClass(typeof(Autodesk.Revit.DB.View)).Cast<Autodesk.Revit.DB.View>().Where(x => x.Name == "Navisworks").First(); // Находим вид с NavisWorks
            }
            catch (Exception)
            {
                TaskDialog.Show("NavisWorks", "В данном проекте отсутствует вид Navisworks или назван неправильно");
                //return Result.Cancelled;
            }

            var elemsNavis = new FilteredElementCollector(doc, viewNavis.Id).WherePasses(logical_or_category).Where(x => View_Classifiers.Codes.Contains(doc.GetElement(x.GetTypeId())?.LookupParameter("Код по классификатору")?.AsString())).ToHashSet();



            foreach (var sheetId in viewsInSheets_) // смотри каждый лист
            {
                foreach (var viewId in sheetId.Value) // смотрим каждый вид
                {
                    
                }
            }



            var my_elemsInViews = elemsInViews.ToDictionary(entry => entry.Key, entry => entry.Value);



        }

    }
}
