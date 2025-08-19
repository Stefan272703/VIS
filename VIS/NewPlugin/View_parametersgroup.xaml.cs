using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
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

namespace VIS.NewPlugin
{
    /// <summary>
    /// Логика взаимодействия для View_parametersgroup.xaml
    /// </summary>
    public partial class View_parametersgroup : Window
    {

        public string selected_parameter { get; set; } // выбранный параметр из выпадающего списка
        public bool IsOK = false;
        public List<string> parameters = new List<string>(); // список параметров, которые хранятся на листе

        public View_parametersgroup()
        {
            InitializeComponent();
        }

        /*private void ComboBox_KeyUp(object sender, KeyEventArgs e)
        {
            foreach (var parameter in parameters) 
            { 
            combobox_parameters.Items.Add(parameter);
            }
        }*/

        private void Button_Click_1(object sender, RoutedEventArgs e)
        {
            selected_parameter = combobox_parameters.Text;
            IsOK = true;
            Close();
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            combobox_parameters.ItemsSource = parameters;
        }
    }
}
