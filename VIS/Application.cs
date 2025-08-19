using System;
using System.IO;
using System.Reflection;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;

namespace Testing_Pipes
{
    internal class Application : IExternalApplication
    {
        static AddInId addInId = new AddInId(new Guid("D432C695-E848-4151-BC06-8494D9B56103"));
        private readonly string assemblyPath = Assembly.GetExecutingAssembly().Location;
        public Result OnShutdown(UIControlledApplication application)
        {

            return Result.Succeeded;
        }

        public Result OnStartup(UIControlledApplication application)
        {
            string assemblyLocation = Assembly.GetExecutingAssembly().Location,
                    iconsDirectoryPath = Path.GetDirectoryName(assemblyLocation) + @"\icons\",
                    tabName = "ВИС";
            application.CreateRibbonTab(tabName);
            RibbonPanel ribbon_panel = application.CreateRibbonPanel(tabName, "Трубы и воздуховоды");

            AddPushButton(ribbon_panel, "Параметры воздуховода", assemblyPath, "DuctParameterExporter_namespace.DuctParameterExporter", "Всплывающая подсказка");
            AddPullDownButton(ribbon_panel, "Список команд");
            ribbon_panel.AddSeparator();
            AddPushButton(ribbon_panel, "Новый плагин", assemblyPath, "NewPlugin_namespace.NewPlugin", "Всплывающая подсказка");

            return Result.Succeeded;
        }


        private void AddButtonToPullButton(PulldownButton button, string name, string path, string linkToCommand, string toolTip)
        {
            var data = new PushButtonData(name, name, path, linkToCommand);
            var pushButton = button.AddPushButton(data) as PushButton;
            pushButton.ToolTip = toolTip;
            pushButton.Image = (ImageSource)new BitmapImage(new Uri(@"/VIS;component/Resources/engineer1.png", UriKind.RelativeOrAbsolute));
            pushButton.LargeImage = (ImageSource)new BitmapImage(new Uri(@"/VIS;component/Resources/engineer1.png", UriKind.RelativeOrAbsolute));

        }

        private void FillPullDown(RibbonPanel ribbonPanel, PulldownButtonData data)
        {
            var item = ribbonPanel.AddItem(data) as PulldownButton;
            AddButtonToPullButton(item, "Трубопроводы", assemblyPath, "Test_Pipes_try.Test_pipes", "Трубопроводы - подсказка");
            AddButtonToPullButton(item, "Воздуховоды", assemblyPath, "Test_Ducts_try.Test_ducts", "Трубопроводы - подсказка");
            item.LargeImage = (ImageSource)new BitmapImage(new Uri(@"/VIS;component/Resources/engineer1.png", UriKind.RelativeOrAbsolute));
        }

        private void AddPullDownButton(RibbonPanel ribbonPanel, string name)
        {
            var data = new PulldownButtonData(name, name);
            FillPullDown(ribbonPanel, data);
        }

        private PushButton AddPushButton(RibbonPanel ribbonPanel, string buttonName, string path, string linkToCommand, string toolTip)
        {
            var buttonData = new PushButtonData(buttonName, buttonName, path, linkToCommand);
            var button = ribbonPanel.AddItem(buttonData) as PushButton;
            button.ToolTip = toolTip;
            button.LargeImage = (ImageSource)new BitmapImage(new Uri(@"/VIS;component/Resources/engineer1.png", UriKind.RelativeOrAbsolute));
            return button;
        }
    }


}


