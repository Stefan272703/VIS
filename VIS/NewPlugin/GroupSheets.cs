using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Controls;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;


namespace VIS.NewPlugin
{
    internal class GroupSheets
    {
        static public Document Group_document {  get; set; }
        static public string name_param { get; set; }
        static public Dictionary<string, HashSet<(string, ElementId)>> GetGroup_Sheets()
        {

            Dictionary<string, HashSet<(string, ElementId)>> group_sheets = new Dictionary<string, HashSet<(string, ElementId)>>();

            var sheets = new FilteredElementCollector(Group_document).OfClass(typeof(ViewSheet)).Cast<ViewSheet>().ToHashSet();

            //TaskDialog.Show("LOL", name_param);



            foreach (var sheet in sheets) // поиск каждого листа
            {
                string group = "";
                /*if (sheet.LookupParameter("LVL_Обозначение тома (комплекта)") != null)
                {
                    //TaskDialog.Show("LOL", "Да");
                    group = sheet.LookupParameter("LVL_Обозначение тома (комплекта)").AsValueString(); // получаем параметр и значение данного параметра группы
                    if (sheet.LookupParameter("LVL_Обозначение тома (комплекта)").AsValueString() == null || sheet.LookupParameter("LVL_Обозначение тома (комплекта)").AsValueString() == string.Empty) group = "???";
                    if (!group_sheets.ContainsKey(group)) group_sheets.Add(group, new HashSet<(string, ElementId)>()); //добавляем группу, если ее нет
                    if (group_sheets.ContainsKey(group)) group_sheets[group].Add((sheet.Title, sheet.Id)); // добавляем в данную группу листы
                }*/
                if (sheet.LookupParameter(name_param) != null)
                {
                    //TaskDialog.Show("LOL", "Да");
                    group = sheet.LookupParameter(name_param).AsValueString(); // получаем параметр и значение данного параметра группы
                    if (sheet.LookupParameter(name_param).AsValueString() == null || sheet.LookupParameter(name_param).AsValueString() == string.Empty) group = "???";
                    if (!group_sheets.ContainsKey(group)) group_sheets.Add(group, new HashSet<(string, ElementId)>()); //добавляем группу, если ее нет
                    if (group_sheets.ContainsKey(group)) group_sheets[group].Add((sheet.Title, sheet.Id)); // добавляем в данную группу листы
                }
            }

            return group_sheets;
        }
    }
    
    
}
