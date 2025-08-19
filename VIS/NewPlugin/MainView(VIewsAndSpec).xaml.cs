using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Forms;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Plumbing;
using Autodesk.Revit.UI;

namespace VIS.NewPlugin
{
    /// <summary>
    /// Логика взаимодействия для MainView_VIewsAndSpec_.xaml
    /// </summary>
    public partial class MainView_VIewsAndSpec_ : Window
    {
        private Document _uiDoc;
        public MainView_VIewsAndSpec_(Document uiDoc)
        {
            _uiDoc = uiDoc;
            InitializeComponent();
        }

        public List<ElementId> GetSelectedSheets()
        {
            var selectedIds = new List<ElementId>();

            foreach (CheckBoxItem rootItem in myTreeView.Items)
            {
                CollectSelectedSheets(rootItem, selectedIds);
            }

            return selectedIds;
        }

        private void CollectSelectedSheets(CheckBoxItem item, List<ElementId> selectedIds)
        {
            if (item.IsChecked == true && item.ElementId != null)
            {
                selectedIds.Add(item.ElementId);
            }

            foreach (var child in item.Children)
            {
                CollectSelectedSheets(child, selectedIds);
            }
        }


        public bool IsCancelled { get; private set; } = false;
        public bool IsOK { get; private set; } = false;

        public List<ElementId> SelectedItemsIds { get; private set; } = new List<ElementId>();

        private void Tree_Initialized(object sender, EventArgs e) // инициализация дерева
        {
            var group_sheets = GroupSheets.GetGroup_Sheets();
            myTreeView.Items.Clear();

            foreach (var group in group_sheets)
            {
                var groupItem = new CheckBoxItem
                {
                    Header = group.Key,
                    IsChecked = true
                };

                groupItem.CheckStateChanged += OnSheetSelectionChanged; // Подписываемся на событие

                foreach (var sheet in group.Value)
                {
                    var sheetItem = new CheckBoxItem(groupItem)
                    {
                        Header = sheet.Item1 + "  ",
                        IsChecked = true,
                        ElementId = sheet.Item2
                    };
                    sheetItem.CheckStateChanged += OnSheetSelectionChanged; // Подписываемся на событие
                    groupItem.Children.Add(sheetItem);
                }

                myTreeView.Items.Add(groupItem);
            }
        }

        private void OnSheetSelectionChanged()
        {
            // Обновляем второе дерево с задержкой для избежания множественных обновлений
            Dispatcher.InvokeAsync(() =>
            {
                UpdateCategoryTree();
            }, System.Windows.Threading.DispatcherPriority.Background);
        }
        private void MyTreeView_cat_Initialized(object sender, EventArgs e)
        {
            // Создаем корневые элементы
            var categoriesItem = new CheckBoxItemCat
            {
                Header = "Категории",
                IsChecked = true
            };
            
            var classifierItem = new CheckBoxItemCat
            {
                Header = "Код по классификатору",
                Header_O = "",
                IsChecked = true
            };

            // Получаем выбранные листы
            var selectedSheets = GetSelectedSheets();
            var doc = _uiDoc;

            // Собираем уникальные категории и коды классификатора
            var categories = new HashSet<string>();
            var classifierCodes = new HashSet<(string,string)>();

            foreach (var sheetId in selectedSheets)
            {
                var sheet = doc.GetElement(sheetId) as ViewSheet;
                if (sheet == null) continue;

                // Получаем все виды на листе
                var viewIds = sheet.GetAllPlacedViews();
                foreach (var viewId in viewIds)
                {
                    var view = doc.GetElement(viewId) as Autodesk.Revit.DB.View;
                    if (view == null) continue;

                    // Получаем все элементы на виде
                    var collector = new FilteredElementCollector(doc, view.Id)
                        .WhereElementIsNotElementType()
                        .WhereElementIsViewIndependent();

                    foreach (Element element in collector)
                    {
                        // Получаем категорию элемента
                        Autodesk.Revit.DB.Category elementCategory = element.Category;
                        if (elementCategory != null)
                        {
                            categories.Add(elementCategory.Name);
                        }

                        // Получаем код классификатора
                        var elem_typeId = element.GetTypeId();//LookupParameter("Код по классификатору");
                        if (elem_typeId != ElementId.InvalidElementId)
                        {
                            var param = doc.GetElement(elem_typeId).LookupParameter("Код по классификатору");
                            var param_O = doc.GetElement(elem_typeId).LookupParameter("Описание");
                            if (param != null && param.HasValue && param_O != null && param_O.HasValue)
                            {
                                classifierCodes.Add((param.AsString(),param_O.AsString()));
                            }
                        }
                    }
                }
            }

            // Заполняем дерево категорий
            foreach (var category in categories.OrderBy(c => c))
            {
                categoriesItem.Children.Add(new CheckBoxItemCat(categoriesItem)
                {
                    Header = category,
                    IsChecked = true
                });
            }

            // Заполняем дерево кодов классификатора
            foreach (var code in classifierCodes.OrderBy(c => c))
            {
                classifierItem.Children.Add(new CheckBoxItemCat(classifierItem)
                {
                    Header = code.Item1,
                    Header_O = "    " + code.Item2,
                    IsChecked = true
                });
            }

            myTreeView_cat.Items.Add(categoriesItem);
            myTreeView_cat.Items.Add(classifierItem);
        }
        private void Button_Cancel(object sender, RoutedEventArgs e)
        {
            IsCancelled = true;
            Close();
        }

        private void Button_Ok(object sender, RoutedEventArgs e)
        {
            IsOK = true;
            var selectedItems = GetSelectedSheets();
            this.SelectedItemsIds = selectedItems; // сохраняем для дальнейшего использования
            Close();
        }

        // Получаем список исключенных категорий из TreeView
        public HashSet<string> GetExcludedCategories()
        {
            var excluded = new HashSet<string>();

            foreach (CheckBoxItemCat rootItem in myTreeView_cat.Items)
            {
                if (rootItem.Header.ToString() == "Категории")
                {
                    foreach (var categoryItem in rootItem.Children)
                    {
                        if (categoryItem.IsChecked == false)
                        {
                            excluded.Add(categoryItem.Header);
                        }
                    }
                }
            }

            return excluded;
        }

        // Получаем список исключенных кодов классификатора из TreeView
        public HashSet<string> GetExcludedClassifierCodes()
        {
            var excluded = new HashSet<string>();

            foreach (CheckBoxItemCat rootItem in myTreeView_cat.Items)
            {
                if (rootItem.Header.ToString() == "Код по классификатору")
                {
                    foreach (var codeItem in rootItem.Children)
                    {
                        if (codeItem.IsChecked == false)
                        {
                            excluded.Add(codeItem.Header);
                        }
                    }
                }
            }

            return excluded;
        }

        private void UpdateCategoryTree()
        {
            myTreeView_cat.Items.Clear();

            var categoriesItem = new CheckBoxItemCat { Header = "Категории", IsChecked = true };
            var classifierItem = new CheckBoxItemCat { Header = "Код по классификатору", Header_O = "", IsChecked = true };

            var selectedSheets = GetSelectedSheets();
            var doc = _uiDoc;

            var categories = new HashSet<string>();
            var classifierCodes = new HashSet<(string,string)>();

            foreach (var sheetId in selectedSheets)
            {
                var sheet = doc.GetElement(sheetId) as ViewSheet;
                if (sheet == null) continue;

                // Получаем все виды на листе
                var viewIds = sheet.GetAllPlacedViews();
                foreach (var viewId in viewIds)
                {
                    var view = doc.GetElement(viewId) as Autodesk.Revit.DB.View;
                    if (view == null) continue;

                    // Получаем все элементы на виде
                    var collector = new FilteredElementCollector(doc, view.Id)
                        .WhereElementIsNotElementType()
                        .WhereElementIsViewIndependent();

                    foreach (Element element in collector)
                    {
                        // Получаем категорию элемента
                        Autodesk.Revit.DB.Category elementCategory = element.Category;
                        if (elementCategory != null)
                        {
                            categories.Add(elementCategory.Name);
                        }

                        // Получаем код классификатора
                        var elem_typeId = element.GetTypeId();//LookupParameter("Код по классификатору");
                        if (elem_typeId != ElementId.InvalidElementId)
                        {
                            var param = doc.GetElement(elem_typeId).LookupParameter("Код по классификатору");
                            var param_O = doc.GetElement(elem_typeId).LookupParameter("Описание");
                            if (param != null && param.HasValue && param_O != null && param_O.HasValue)
                            {
                                classifierCodes.Add((param.AsString(), param_O.AsString()));
                            }
                        }
                    }
                }
            }

            foreach (var category in categories.OrderBy(c => c))
            {
                categoriesItem.Children.Add(new CheckBoxItemCat(categoriesItem)
                {
                    Header = category,
                    IsChecked = true
                });
            }

            foreach (var code in classifierCodes.OrderBy(c => c))
            {
                classifierItem.Children.Add(new CheckBoxItemCat(classifierItem)
                {
                    Header = code.Item1,
                    Header_O = "    " + code.Item2,
                    IsChecked = true
                });
            }

            myTreeView_cat.Items.Add(categoriesItem);
            myTreeView_cat.Items.Add(classifierItem);
        }
    }
    public class CheckBoxItem : INotifyPropertyChanged
    {
        private bool? _isChecked = false;
        private string _header;
        private CheckBoxItem _parent;

        public string Header
        {
            get => _header;
            set { _header = value; OnPropertyChanged(); }
        }

        public bool? IsChecked
        {
            get => _isChecked;
            set { SetIsChecked(value, true, true); }
        }

        public ElementId ElementId { get; set; }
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

    public class CheckBoxItemCat : INotifyPropertyChanged
    {
        private bool? _isChecked = false;
        private string _header;
        private string _header_O;
        private CheckBoxItemCat _parent;

        public string Header
        {
            get => _header;
            set { _header = value; OnPropertyChanged(); }
        }

        public string Header_O
        {
            get => _header_O;
            set { _header_O = value; OnPropertyChanged(); }
        }
        public bool? IsChecked
        {
            get => _isChecked;
            set { SetIsChecked(value, true, true); }
        }

        public ObservableCollection<CheckBoxItemCat> Children { get; } = new ObservableCollection<CheckBoxItemCat>();

        public event PropertyChangedEventHandler PropertyChanged;

        public CheckBoxItemCat(CheckBoxItemCat parent = null)
        {
            _parent = parent;
        }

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
