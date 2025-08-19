using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;
using System.Xml.Linq;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Plumbing;
using Autodesk.Revit.UI;

namespace VIS.NewPlugin
{
    /// <summary>
    /// Логика взаимодействия для View_Categories.xaml
    /// </summary>
    public partial class View_Categories : Window
    {

        public Dictionary<ElementId, HashSet<(string,string)>> categories = new Dictionary<ElementId, HashSet<(string, string)>>(); // Категория, список кодов, относящихся к данной категории
        static public  Dictionary<ElementId ,HashSet<ElementId>> viewsInsheet = new Dictionary<ElementId, HashSet<ElementId>>();

        static public Dictionary<ElementId, HashSet<(string, string)>> selected_categories = new Dictionary<ElementId, HashSet<(string, string)>>();

        private List<ElementId> _selected_sheets_Specs;
        private List<ElementId> _selected_sheets_Views;
        private Document _document;

        public class CategoryInfo
        {
            public ElementId CategoryId { get; set; }
            public HashSet<string> ClassifierCodes { get; set; }

            // Свойство только для чтения, которое возвращает словарь с одной категорией
            public Dictionary<ElementId, HashSet<string>> Info =>
                new Dictionary<ElementId, HashSet<string>> { { CategoryId, ClassifierCodes } };
        }


        public View_Categories(List<ElementId> Selected_sheets_Specs, List<ElementId> Selected_sheets_Views, Document doc)
        {
            _selected_sheets_Specs = Selected_sheets_Specs; // получаем спецификации на выбранных листах
            _selected_sheets_Views = Selected_sheets_Views; // получаем виды на выбранных листах
            _document = doc;
            InitializeComponent();
        }

        public Dictionary<ElementId, HashSet<(string,string)>> GetSelectedCategoriesWithCodes()
        {
            var selected_cat_classifiers = new Dictionary<ElementId, HashSet<(string, string)>>();

            foreach (CheckBoxItem rootItem in TreeView_categories.Items)
            {
                CollectSelectedCategories(rootItem, selected_cat_classifiers);
            }

            return selected_cat_classifiers;
        }

        private void CollectSelectedCategories(CheckBoxItem item, Dictionary<ElementId, HashSet<(string,string)>> selected_cat_classifiers)
        {
            if (item.IsChecked == true && item.ElementId != null)
            {
                selected_cat_classifiers.Add(item.ElementId, item.Classifiers); // Добавляем к категории коды по классификатору
            }

            foreach (var child in item.Children)
            {
                
                CollectSelectedCategories(child, selected_cat_classifiers);
            }
        }



        private void Button_Classifiers(object sender, RoutedEventArgs e)
        {
            //var selectedCategories = GetSelectedCategoriesWithCodes(); // получаем список категорий и кодов по классификатору для данной категории

            View_Classifiers view_Classifiers = new View_Classifiers(GetSelectedCategoriesWithCodes(), _document);
            selected_categories = GetSelectedCategoriesWithCodes();
            view_Classifiers.Owner = this; // Устанавливаем владельца (Owner) для второго окна
            this.IsEnabled = false; // Делаем первое окно неактивным(необязательно, так как Owner автоматически управляет этим)
            view_Classifiers.Closed += (s, args) => this.IsEnabled = true; // Подписываемся на событие закрытия второго окна, чтобы снова активировать первое
            view_Classifiers.ShowDialog();
        }

        private void Button_Back(object sender, RoutedEventArgs e)
        {
            this.Close();
        }

        private void TreeView_categories_Initialized(object sender, EventArgs e)
        {
            TreeView_categories.Items.Clear(); // очищаем заранее дерево перед внесением новых данных

            var groupItem = new CheckBoxItem 
            { 
                Header = "Категории",
                IsChecked = true,
            };

            var viewsIds = new FilteredElementCollector(_document).OfClass(typeof(View)).ToElementIds().ToHashSet(); // получаем все виды в проекте
            var specsIds = new FilteredElementCollector(_document).OfClass(typeof(ViewSchedule)).ToElementIds().ToHashSet();
            Categories all_categories = _document.Settings.Categories;

            List<ElementFilter> categoryFilters = new List<ElementFilter>();


            foreach (var sheetId in _selected_sheets_Specs) // получаем листы только со спецификациями 
            {
                ViewSheet sheet = _document.GetElement(sheetId) as ViewSheet;
                GetSpecsFromSheets(sheet, viewsIds, specsIds);
            }
            foreach (var sheetId in _selected_sheets_Views) // получаем листы с графической частью
            {
                ViewSheet sheet = _document.GetElement(sheetId) as ViewSheet;
                GetViewsFromSheets(sheet, viewsIds, specsIds);
            }
            /*foreach (var sheetId in _selected_sheets_Views) // получаем листы только с графической частью
            {

            }*/
            GetCategoriesFromViews();


            foreach (var categoryId in categories)
            {
                //Category my_category = Category.GetCategory(_document, categoryId);
                if (categoryId.Key.IntegerValue < 0)
                {
                    BuiltInCategory bic = (BuiltInCategory)categoryId.Key.IntegerValue;
                    string categoryName = LabelUtils.GetLabelFor(bic);

                    HashSet<(string, string)> my_classifiers = new HashSet<(string,string)>();
                    foreach (var classifier in categoryId.Value) // смотри каждый код по классификатору, который относится к данной категории
                    {
                        my_classifiers.Add((classifier.Item1, classifier.Item2));
                    }


                    var check_item = new CheckBoxItem
                    {
                        Header = categoryName,
                        ElementId = categoryId.Key,
                        Classifiers = my_classifiers,
                        IsChecked = true,
                        //ElementId = categoryId.Key,
                    };
                    groupItem.Children.Add(check_item);
                }
            }

            TreeView_categories.Items.Add(groupItem);
            
        }



        private void GetViewsFromSheets(ViewSheet sheet , HashSet<ElementId> viewsIds, HashSet<ElementId> specIds) // смотри листы только с графической частью и без легенды
        {
            //ElementClassFilter filterSchedule = new ElementClassFilter(typeof(ScheduleSheetInstance));
            foreach (var viewId in viewsIds)
            {
                var view = (View)_document.GetElement(viewId);
                string title = view.Title;
                if (sheet.GetAllPlacedViews().Contains(viewId) && !title.Contains("Легенда:"))
                {
                    if (!viewsInsheet.ContainsKey(sheet.Id)) viewsInsheet.Add(sheet.Id, new HashSet<ElementId>());
                    viewsInsheet[sheet.Id].Add(viewId);  //views.Add(viewId); // получаем виды, согласно критерию
                }
                /*else if(sheet.GetAllPlacedViews().Count() == 0)
                {
                    var scheduleIds = sheet.GetDependentElements(filterSchedule); // получаем спецификации на листе
                    foreach (var scheduleId in scheduleIds)
                    {
                        var schedule = _document.GetElement(scheduleId) as ScheduleSheetInstance;
                        if (!viewsInsheet.ContainsKey(sheet.Id)) viewsInsheet.Add(sheet.Id, new HashSet<ElementId>());
                        viewsInsheet[sheet.Id].Add(schedule.ScheduleId); // получаем вид из вставки 
                    }
                }*/
            }
            //bool flag = true;
            
            // проверка на лист, в котором только легенда и спецификация
            //if (flag)
            //{
            //    HashSet<ElementId> collection = new HashSet<ElementId>();
            //    foreach (var viewId in viewsIds)
            //    {
            //        var view = (View)_document.GetElement(viewId);
            //        string title = view.Title;
            //        if (sheet.GetAllPlacedViews().Contains(viewId) && title.Contains("Легенда:")) // если этот вид является легендой
            //        {
            //            continue; // пропускаем
            //        }
            //        else if(sheet.GetAllPlacedViews().Contains(viewId) && !title.Contains("Легенда:")) // иначе если это просто вид
            //        {
            //            collection.Add(viewId); //  добавляем данный вид
            //            break;
            //        }
            //    }
            //    if (collection.Count() == 0) // если количество видов равно нулю, то получаем спецификации на данном листе
            //    {
            //        //TaskDialog.Show("LOL", sheet.Title);
            //        var scheduleIds = sheet.GetDependentElements(filterSchedule); // получаем спецификации на листе
            //        foreach (var scheduleId in scheduleIds)
            //        {
            //            var schedule = _document.GetElement(scheduleId) as ScheduleSheetInstance;
            //            if (!viewsInsheet.ContainsKey(sheet.Id)) viewsInsheet.Add(sheet.Id, new HashSet<ElementId>());
            //            viewsInsheet[sheet.Id].Add(schedule.ScheduleId); // получаем вид из вставки 
            //        }
            //    }
            //}
        }
        private void GetSpecsFromSheets(ViewSheet sheet, HashSet<ElementId> viewsIds, HashSet<ElementId> specIds)
        {
            ElementClassFilter filterSchedule = new ElementClassFilter(typeof(ScheduleSheetInstance));
            //foreach (var viewId in viewsIds)
            //{
                //var view = (View)_document.GetElement(viewId);
                //string title = view.Title;
                //if (sheet.GetAllPlacedViews().Contains(viewId) && !title.Contains("Легенда:"))
                //{
                //    if (!viewsInsheet.ContainsKey(sheet.Id)) viewsInsheet.Add(sheet.Id, new HashSet<ElementId>());
                //    viewsInsheet[sheet.Id].Add(viewId);  //views.Add(viewId); // получаем виды, согласно критерию
                //}
                //else if (sheet.GetAllPlacedViews().Count() == 0)
                //{
                    var scheduleIds = sheet.GetDependentElements(filterSchedule); // получаем спецификации на листе
                    foreach (var scheduleId in scheduleIds)
                    {
                        var schedule = _document.GetElement(scheduleId) as ScheduleSheetInstance;
                        if (!viewsInsheet.ContainsKey(sheet.Id)) viewsInsheet.Add(sheet.Id, new HashSet<ElementId>());
                        viewsInsheet[sheet.Id].Add(schedule.ScheduleId); // получаем вид из вставки 
                    }
                //}
            //}
            //bool flag = true;

            //// проверка на лист, в котором только легенда и спецификация
            //if (flag)
            //{
            //    HashSet<ElementId> collection = new HashSet<ElementId>();
            //    foreach (var viewId in viewsIds)
            //    {
            //        var view = (View)_document.GetElement(viewId);
            //        string title = view.Title;
            //        if (sheet.GetAllPlacedViews().Contains(viewId) && title.Contains("Легенда:")) // если этот вид является легендой
            //        {
            //            continue; // пропускаем
            //        }
            //        else if (sheet.GetAllPlacedViews().Contains(viewId) && !title.Contains("Легенда:")) // иначе если это просто вид
            //        {
            //            collection.Add(viewId); //  добавляем данный вид
            //            break;
            //        }
            //    }
            //    if (collection.Count() == 0) // если количество видов равно нулю, то получаем спецификации на данном листе
            //    {
            //        //TaskDialog.Show("LOL", sheet.Title);
            //        var scheduleIds = sheet.GetDependentElements(filterSchedule); // получаем спецификации на листе
            //        foreach (var scheduleId in scheduleIds)
            //        {
            //            var schedule = _document.GetElement(scheduleId) as ScheduleSheetInstance;
            //            if (!viewsInsheet.ContainsKey(sheet.Id)) viewsInsheet.Add(sheet.Id, new HashSet<ElementId>());
            //            viewsInsheet[sheet.Id].Add(schedule.ScheduleId); // получаем вид из вставки 
            //        }
            //    }
            //}
        }
        private void GetCategoriesFromViews()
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
                BuiltInCategory.OST_Camera_Lines,
                BuiltInCategory.OST_SunStudy,
                BuiltInCategory.OST_LegendComponents,
                BuiltInCategory.OST_PreviewLegendComponents
            };


            //TaskDialog.Show("Начало", "Начало");
            HashSet<string> my_categories = new HashSet<string>();
            Categories all_categories = _document.Settings.Categories;
            IList<ElementFilter> elem_filter = new List<ElementFilter>();
            //LogicalOrFilter my_filter = null;
            foreach (Category my_category in all_categories)
            {
                ElementCategoryFilter filter_cat = new ElementCategoryFilter(my_category.Id);
                elem_filter.Add(filter_cat);
            }

            LogicalOrFilter logical_or_ = new LogicalOrFilter(elem_filter);
            //ElementCategoryFilter filter_cat = new ElementCategoryFilter();
            var collector = new FilteredElementCollector(_document).WherePasses(logical_or_).WhereElementIsViewIndependent().Where(x => x.Category != null 
                                                                                                    && _document.GetElement(x.GetTypeId()) != null
                                                                                                    ).ToHashSet();


            foreach (var elem in collector)
            {

                Element typeelem = _document.GetElement(elem.GetTypeId());

                if ((!categories.ContainsKey(elem.Category.Id))
                    || !categories[elem.Category.Id].Contains((typeelem.LookupParameter("Код по классификатору").AsValueString(), typeelem.LookupParameter("Описание по классификатору").AsValueString())))
                {
                    if (typeelem.LookupParameter("Код по классификатору") != null)
                    {
                        string name_code = typeelem.LookupParameter("Код по классификатору").AsValueString();
                        string name_description = typeelem.LookupParameter("Описание по классификатору").AsValueString();
                        if (!categories.ContainsKey(elem.Category.Id)) // проверка, что если категория не содержит id
                        {
                            categories.Add(elem.Category.Id, new HashSet<(string, string)>());
                            categories[elem.Category.Id].Add((name_code, name_description));
                        }
                        else
                        {
                            categories[elem.Category.Id].Add((name_code, name_description));
                        }
                    }

                }


            }

        }

        private class CheckBoxItem : INotifyPropertyChanged
        {
            private bool? _isChecked = false;
            private string _header;
            private ElementId _elementid;
            private HashSet<(string,string)> _classifiers;
            private CheckBoxItem _parent;

            public string Header
            {
                get => _header;
                set { _header = value; OnPropertyChanged(); }
            }
            public ElementId ElementId
            {
                get => _elementid;
                set { _elementid = value; OnPropertyChanged(); }
            }

            public HashSet<(string, string)> Classifiers
            {
                get => _classifiers;
                set { _classifiers = value; OnPropertyChanged(); }
            }

            public bool? IsChecked
            {
                get => _isChecked;
                set { SetIsChecked(value, true, true); }
            }

            //public ElementId ElementId { get; set; }
            public ObservableCollection<CheckBoxItem> Children { get; } = new ObservableCollection<CheckBoxItem>();

            public event PropertyChangedEventHandler PropertyChanged;

            public CheckBoxItem(CheckBoxItem parent = null)
            {
                _parent = parent;
            }

            public event Action CheckStateChanged;

            private void SetIsChecked(bool? value, bool updateChildren, bool updateParent)
            {
                if (_isChecked == value) return;

                _isChecked = value;
                OnPropertyChanged(nameof(IsChecked));

                if (updateChildren && _isChecked.HasValue)
                {
                    foreach (var child in Children)
                    {
                        child.SetIsChecked(_isChecked, true, false);
                    }
                }

                if (updateParent && _parent != null)
                {
                    _parent.VerifyCheckState();
                }

                CheckStateChanged?.Invoke(); // Добавляем вызов события
            }

            private void VerifyCheckState()
            {
                bool? state = null;
                for (int i = 0; i < Children.Count; ++i)
                {
                    bool? current = Children[i].IsChecked;
                    if (i == 0)
                    {
                        state = current;
                    }
                    else if (state != current)
                    {
                        state = null;
                        break;
                    }
                }
                SetIsChecked(state, false, true);
            }

            protected virtual void OnPropertyChanged([CallerMemberName] string propertyName = null)
            {
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
            }
        }

    }
}
