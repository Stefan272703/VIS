using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;

namespace Test_Ducts_try
{
    [Transaction(TransactionMode.Manual)]
    internal class Test_ducts : IExternalCommand
    {
        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
        {
            TaskDialog.Show("Тест", "Тестовая проверка второй кнопки");
            return Result.Succeeded;
        }
    }
}
