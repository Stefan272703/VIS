using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Plumbing;
using Autodesk.Revit.UI;
using OfficeOpenXml;
using OfficeOpenXml.Style;




namespace Test_Pipes_try
{
    [Transaction(TransactionMode.Manual)]
    public class Test_pipes : IExternalCommand
    {
        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
        {
            //VisibleElementsInCropBox visibleElementsInCropBox = new VisibleElementsInCropBox();
            // окно (Forms) работает!
            //string text = window.textBox1.Text;
            //TaskDialog.Show("Проверка", text);
            Stopwatch stopwatch = Stopwatch.StartNew(); // засечка работы программы

            UIDocument uiDoc = commandData.Application.ActiveUIDocument;
            Document doc = uiDoc.Document;

            /*var collector = new FilteredElementCollector(doc).OfClass(typeof(SharedParameterElement));
            string lol = "";
            foreach(var col in collector)
            {
                lol += col.Name + "\n";
            }
            TaskDialog.Show("LOL", lol);*/

            // листы в проекте
            List<ViewSheet> sheets = new FilteredElementCollector(doc).OfClass(typeof(ViewSheet))
                                                                      .Cast<ViewSheet>()
                                                                      .ToList();

            Dictionary<ViewSheet, List<Viewport>> ViewportsInSheets = new Dictionary<ViewSheet, List<Viewport>>();// словарь хранение видов в каждом листе
            foreach (ViewSheet sheet in sheets)
            {
                //List<Viewport> viewportsInSheet = new FilteredElementCollector(doc, sheet.Id).OfClass(typeof(Viewport)) // фильрация видов на каждом листе
                //                                                                            .Cast<Viewport>()
                //                                                                            .ToList();

                var viewportInSheetID = sheet.GetAllViewports();
                ICollection<Viewport> viewports = new List<Viewport>();
                foreach (var viewport in viewportInSheetID)
                {
                    viewports.Add(doc.GetElement(viewport) as Viewport);

                }
                ViewportsInSheets[sheet] = viewports.ToList(); // сохранение в словарь видов в определнный лист

            }

            Dictionary<Viewport, List<Pipe>> pipesInViewports = new Dictionary<Viewport, List<Pipe>>(); // словарь хранение каждого воздуховода в виде

            //аннотации на видовых планах
            Dictionary<Viewport, List<Dimension>> dimensionsInViewports = new Dictionary<Viewport, List<Dimension>>(); // словарь хранение каждого размера в виде
            Dictionary<Viewport, List<IndependentTag>> tagsInViewports = new Dictionary<Viewport, List<IndependentTag>>(); // словарь хранение каждой метки в виде
            Dictionary<Viewport, List<SpotDimension>> spotdimensionsInViewports = new Dictionary<Viewport, List<SpotDimension>>(); // словарь хранение каждой высотной отметки в виде

            // неправильные трубопроводы (без аннотаций) (на каждом виде)
            Dictionary<Viewport, List<Pipe>> wrong_dimensions_pipes_onViewport = new Dictionary<Viewport, List<Pipe>>();// словарь ID трубопроводов, которые находятся на виде и которые не имеют привязки к размеру
            Dictionary<Viewport, List<Pipe>> wrong_tags_pipes_onViewport = new Dictionary<Viewport, List<Pipe>>();// словарь ID трубопроводов, которые находятся на виде и которые не имеют привязки к метке
            Dictionary<Viewport, List<Pipe>> wrong_spotdimensions_pipes_onViewport = new Dictionary<Viewport, List<Pipe>>();// словарь ID трубопроводов, которые находятся на виде и которые не имеют привязки к высотной отметке

            //неправильыне трубопроводы (без аннотаций) (во всех видах) (будут убираться значения)
            List<Pipe> all_wrong_dimensions_pipes = new List<Pipe>();

            foreach (var sheet in ViewportsInSheets)
            {
                foreach (var viewport in sheet.Value)
                {
                    List<Pipe> pipes = new FilteredElementCollector(doc, viewport.ViewId).OfClass(typeof(Pipe))
                                                                                     .Cast<Pipe>()
                                                                                     .ToList();




                    List<Dimension> dimensions = new FilteredElementCollector(doc, viewport.ViewId).OfClass(typeof(Dimension))
                                                                 .Cast<Dimension>()
                                                                 .ToList();

                    List<IndependentTag> tags = new FilteredElementCollector(doc, viewport.ViewId).OfClass(typeof(IndependentTag))
                                             .Cast<IndependentTag>()
                                             .ToList();
                    List<SpotDimension> spotdimensions = new FilteredElementCollector(doc, viewport.ViewId).OfClass(typeof(SpotDimension))
                                             .Cast<SpotDimension>()
                                             .ToList();

                    // трубы и аннотации на видовых планах
                    pipesInViewports[viewport] = new List<Pipe>(pipes);
                    dimensionsInViewports[viewport] = new List<Dimension>(dimensions);
                    tagsInViewports[viewport] = new List<IndependentTag>(tags);
                    spotdimensionsInViewports[viewport] = new List<SpotDimension>(spotdimensions);
                }
            }

            //TaskDialog.Show("Поиск", "Стоп поиск");
            #region b (Новый вариант) Логика фильтрации трубопроводов по одной высоте (в будущем проапгредйить для "прямоугольных воздуховодов и лотков")

            // словарь хранения труб одной высоты на определенном 3D-виде на определенном листе
            // Ключ - 3D-вид на листе, {Значение (Ключ - Высота трубы, Значение{трубопроводы})}
            Dictionary<Viewport, Dictionary<string, List<Pipe>>> pipesWithOneHeightInView3D = new Dictionary<Viewport, Dictionary<string, List<Pipe>>>();

            #region  b.1 поиск труб одной высоты на каждом 3d-виде
            //Поиск труб одной высоты на каждом 3D-виде
            foreach (var viewport in ViewportsInSheets) // поиск вьюпортов на каждом листе
            {
                foreach (var view3D in viewport.Value) // поиск 3D-видов   
                {
                    if (doc.GetElement(view3D.ViewId) is View3D)// проверка, что вьюпорт это 3D-вид
                    {
                        Dictionary<string, List<Pipe>> pipesWithOneHeight = new Dictionary<string, List<Pipe>>(); // словарь хранения трубопроводов на одной высоте
                        foreach (var pipe in pipesInViewports[view3D]) // поиск труб на определенном 3d-виде
                        {
                            if (Math.Abs(pipe.get_Parameter(BuiltInParameter.RBS_PIPE_SLOPE).AsDouble()) <= 0.05 && pipe.get_Parameter(BuiltInParameter.RBS_PIPE_SLOPE).HasValue)
                            {
                                double heightpipe = Math.Truncate(Convert.ToDouble(pipe.get_Parameter(BuiltInParameter.RBS_START_OFFSET_PARAM).AsValueString()));

                                if (!pipesWithOneHeight.ContainsKey("")) // нет ли данного ключа в данном словаре
                                {
                                    pipesWithOneHeight.Add("", new List<Pipe>()); // создаем новый ключ (высота трубы)
                                }
                                pipesWithOneHeight[""].Add(pipe);
                            }
                        }
                        pipesWithOneHeightInView3D.Add(view3D, pipesWithOneHeight); // сохранение в pipesWithOneHeightInView3D группы трубопроводов по высоте на определенном вьюпорте(3D-виде)
                    }
                }
            }

            #endregion

            Dictionary<Viewport, Dictionary<string, Dictionary<string, List<Pipe>>>> groupConnectedPipesWithOneHeightInView3D = new Dictionary<Viewport, Dictionary<string, Dictionary<string, List<Pipe>>>>();
            #region  b.2 словарь хранения соседних труб по соединению одной высоты на определенном 3D-виде на определенном листе
            // словарь хранения групп трубопроводов по соединению одной высоты на определенном 3D-виде на определенном листе
            // Ключ - 3D - вид на листе, { Значение (Ключ - высота, Значение { Ключ - группа, Значение {трубопроводы} })}
            //Dictionary<Viewport, Dictionary<double, Dictionary<string, List<Pipe>>>> groupConnectedPipesWithOneHeightInView3D = new Dictionary<Viewport, Dictionary<double, Dictionary<string, List<Pipe>>>>();
            // Новый код
            foreach (var view3d in pipesWithOneHeightInView3D) // Перебираем каждый план
            {
                int i = 0;
                string group = "Группа " + i + ":";
                GC.Collect();      // Принудительный запуск GC
                GC.WaitForPendingFinalizers(); // Ждем завершения финализаторов
                GC.Collect();      // Повторно вызываем GC (иногда помогает)
                Thread.Sleep(50);  // Даем немного времени системе освободить память

                foreach (var height in view3d.Value) // Перебираем группы труб по соосности
                {
                    i = 1;

                    foreach (var main_pipe in height.Value) // Берем каждую главную трубу
                    {
                        group = "Группа " + i + ":";

                        HashSet<int> list_fit = new HashSet<int>(); // Храним ID фиттингов для быстрого поиска
                        Queue<Connector> queue = new Queue<Connector>(); // Очередь для BFS

                        // Добавляем все соединители основной трубы в очередь
                        foreach (Connector connector in main_pipe.ConnectorManager.Connectors)
                        {
                            queue.Enqueue(connector);
                        }

                        // BFS: обходим все фиттинги
                        while (queue.Count > 0)
                        {
                            Connector currentConnector = queue.Dequeue();

                            foreach (Connector connectedConnector in currentConnector.AllRefs)
                            {
                                if (connectedConnector.Owner is FamilyInstance fitting)
                                {
                                    int fittingId = fitting.Id.IntegerValue;

                                    // Если фиттинг уже обработан, пропускаем
                                    if (list_fit.Contains(fittingId)) continue;

                                    list_fit.Add(fittingId); // Добавляем фиттинг в список обработанных

                                    // Добавляем все соединения этого фиттинга в очередь
                                    foreach (Connector conn in fitting.MEPModel.ConnectorManager.Connectors)
                                    {
                                        queue.Enqueue(conn);
                                    }
                                }
                                if (connectedConnector.Owner is FlexPipe flexpipe)
                                {
                                    int flexpipeid = flexpipe.Id.IntegerValue;

                                    // если изогнутая труба обработана, пропускаем
                                    if (list_fit.Contains(flexpipeid)) continue;

                                    list_fit.Add(flexpipeid); // добавляем изогнутую трубу в список обработанных

                                    //Добавляем все соединения этой изогнутой трубы в очередь
                                    foreach (Connector conn in flexpipe.MEPSystem.ConnectorManager.Connectors)
                                    {
                                        queue.Enqueue(conn);
                                    }
                                }
                            }
                        }

                        // Проверяем все соседние трубы
                        foreach (var con_pipe in height.Value)
                        {
                            if (con_pipe == main_pipe) // Если это та же труба, просто добавляем в группу
                            {
                                AddPipeToDictionaryHeight(view3d.Key, height.Key, group, main_pipe);
                                continue;
                            }

                            // Проверяем, соединена ли труба через один из найденных фиттингов
                            bool isConnected = con_pipe.ConnectorManager.Connectors
                                .Cast<Connector>()
                                .SelectMany(conn => conn.AllRefs.Cast<Connector>())
                                .Any(connected => connected.Owner is FamilyInstance fit && list_fit.Contains(fit.Id.IntegerValue));

                            if (!isConnected)
                            {
                                isConnected = ArePipeEndsCloseEnough(main_pipe, con_pipe);
                            }

                            if (isConnected)
                            {
                                AddPipeToDictionaryHeight(view3d.Key, height.Key, group, main_pipe);
                                groupConnectedPipesWithOneHeightInView3D[view3d.Key][height.Key][group].Add(con_pipe);
                            }

                        }
                        i++;
                    }
                }
            }

            pipesWithOneHeightInView3D.Clear();
            /*string checking_1 = "";

            foreach (var view3d in groupConnectedPipesWithOneHeightInView3D)
            {
                checking_1 += view3d.Key.Name + "\n";
                foreach (var height in view3d.Value)
                {
                    checking_1 += "Высота " + height.Key + "\n";
                    foreach (var group in height.Value)
                    {
                        checking_1 += group.Key + " ";
                        foreach(var pipe in group.Value)
                        {
                            checking_1 += pipe.Id + ", ";
                        }
                        checking_1 += "\n";
                    }
                    checking_1 += "\n";
                }
                checking_1 += "\n";
            }

            TaskDialog.Show("Проверка", checking_1);*/

            #endregion

            Dictionary<Viewport, Dictionary<string, Dictionary<string, List<Pipe>>>> new_groupConnectedPipesWithOneHeightInView3D = new Dictionary<Viewport, Dictionary<string, Dictionary<string, List<Pipe>>>>();
            #region b.3 Группировка последовательно расположенных труб по высоте на определенном виде, на определенном листе
            // Новая группировка (начать здесь!)
            // словарь хранения группы трубопроводов по одной высоте, которые присоединены
            //Dictionary<Viewport, Dictionary<double, Dictionary<string, List<Pipe>>>> new_groupConnectedPipesWithOneHeightInView3D = new Dictionary<Viewport, Dictionary<double, Dictionary<string, List<Pipe>>>>();
            string my_group = "";
            foreach (var view3d in groupConnectedPipesWithOneHeightInView3D) // смотрим каждый вид
            {
                foreach (var height in view3d.Value) // смотрим каждую высоту на определнном 3d виде
                {
                    int cor = 1;
                    int x = 1;
                    my_group = "Группа " + x + ":";
                    List<int> deactivate_iterator = new List<int>();// деактивированные итераторы
                    Dictionary<int, string> iterator_group = new Dictionary<int, string>();


                    foreach (var group_i in height.Value)
                    {
                        iterator_group.Add(cor, group_i.Key);
                        cor++;
                    }


                    foreach (var iter in iterator_group)
                    {
                        my_group = "Группа " + x + ":";
                        if (deactivate_iterator.Contains(iter.Key))
                        {
                            continue;
                        }

                        for (int i = 1; i <= iterator_group.Count; i++)
                        {

                            if (deactivate_iterator.Contains(i))
                            {
                                continue;
                            }

                            if (!new_groupConnectedPipesWithOneHeightInView3D.ContainsKey(view3d.Key)) new_groupConnectedPipesWithOneHeightInView3D.Add(view3d.Key, new Dictionary<string, Dictionary<string, List<Pipe>>>());
                            if (!new_groupConnectedPipesWithOneHeightInView3D[view3d.Key].ContainsKey(height.Key)) new_groupConnectedPipesWithOneHeightInView3D[view3d.Key].Add(height.Key, new Dictionary<string, List<Pipe>>());
                            if (!new_groupConnectedPipesWithOneHeightInView3D[view3d.Key][height.Key].ContainsKey(my_group)) new_groupConnectedPipesWithOneHeightInView3D[view3d.Key][height.Key].Add(my_group, new List<Pipe>());

                            if (new_groupConnectedPipesWithOneHeightInView3D[view3d.Key][height.Key][my_group].Count == 0)
                            {
                                new_groupConnectedPipesWithOneHeightInView3D[view3d.Key][height.Key][my_group].AddRange(groupConnectedPipesWithOneHeightInView3D[view3d.Key][height.Key][iterator_group[i]]);
                                deactivate_iterator.Add(i);
                                i = 1;
                            }

                            else
                            {
                                foreach (var contain in groupConnectedPipesWithOneHeightInView3D[view3d.Key][height.Key][iterator_group[i]])
                                {
                                    if (new_groupConnectedPipesWithOneHeightInView3D[view3d.Key][height.Key][my_group].Contains(contain))
                                    {
                                        new_groupConnectedPipesWithOneHeightInView3D[view3d.Key][height.Key][my_group] = new_groupConnectedPipesWithOneHeightInView3D[view3d.Key][height.Key][my_group]
                                                                                .Union(groupConnectedPipesWithOneHeightInView3D[view3d.Key][height.Key][iterator_group[i]])
                                                                                .ToList();

                                        deactivate_iterator.Add(i);

                                        i = 1;
                                        break;
                                    }
                                }
                            }

                        }
                        x++;
                    }
                }
            }

            groupConnectedPipesWithOneHeightInView3D.Clear();
            /*
            string checking_2 = "";

            foreach (var view3d in new_groupConnectedPipesWithOneHeightInView3D)
            {
                checking_2 += view3d.Key.Name + "\n";
                foreach (var height in view3d.Value)
                {
                    checking_2 += "Высота " + height.Key + "\n";
                    foreach (var group in height.Value)
                    {
                        checking_2 += group.Key + " ";
                        foreach (var pipe in group.Value)
                        {
                            checking_2 += pipe.Id + ", ";
                        }
                        checking_2 += "\n";
                    }
                    checking_2 += "\n";
                }
                checking_2 += "\n";
            }

            TaskDialog.Show("Проверка", checking_2);
            */
            #endregion

            Dictionary<Viewport, Dictionary<string, Dictionary<string, List<Pipe>>>> groupConnectedParallelPipesWithOneHeightInView3D = new Dictionary<Viewport, Dictionary<string, Dictionary<string, List<Pipe>>>>();
            #region b.4 (группировка параллельных последовательных труб с отсупом в 300 мм)
            foreach (var view3d in new_groupConnectedPipesWithOneHeightInView3D)
            {
                GC.Collect();
                GC.WaitForPendingFinalizers();
                GC.Collect();
                Thread.Sleep(50);

                groupConnectedParallelPipesWithOneHeightInView3D.Add(view3d.Key, new Dictionary<string, Dictionary<string, List<Pipe>>>());

                foreach (var height in view3d.Value)
                {
                    groupConnectedParallelPipesWithOneHeightInView3D[view3d.Key].Add(height.Key, new Dictionary<string, List<Pipe>>());
                    HashSet<string> used_groups = new HashSet<string>();

                    foreach (var group1 in height.Value)
                    {
                        if (used_groups.Contains(group1.Key)) continue;

                        Queue<string> queue = new Queue<string>();
                        queue.Enqueue(group1.Key);

                        List<Pipe> combinedPipes = new List<Pipe>(group1.Value);
                        used_groups.Add(group1.Key);

                        while (queue.Count > 0)
                        {
                            string currentGroup = queue.Dequeue();
                            var currentPipes = height.Value[currentGroup];

                            foreach (var group2 in height.Value)
                            {
                                if (used_groups.Contains(group2.Key)) continue;

                                bool shouldMerge = false;

                                foreach (var pipe1 in currentPipes)
                                {
                                    foreach (var pipe2 in group2.Value)
                                    {
                                        if (Math.Abs(
                                            Convert.ToDouble(pipe1.get_Parameter(BuiltInParameter.RBS_PIPE_INVERT_ELEVATION).AsValueString()) -
                                            Convert.ToDouble(pipe2.get_Parameter(BuiltInParameter.RBS_PIPE_INVERT_ELEVATION).AsValueString())
                                            ) <= 50)
                                        {
                                            if (IsGroupByCosOneandDistance(pipe1, pipe2, 300))
                                            {
                                                shouldMerge = true;
                                                break;
                                            }
                                        }
                                    }
                                    if (shouldMerge) break;
                                }

                                if (shouldMerge)
                                {
                                    used_groups.Add(group2.Key);
                                    queue.Enqueue(group2.Key);
                                    combinedPipes.AddRange(group2.Value);
                                }
                            }
                        }

                        groupConnectedParallelPipesWithOneHeightInView3D[view3d.Key][height.Key].Add(group1.Key, combinedPipes);
                    }
                }
            }

            new_groupConnectedPipesWithOneHeightInView3D.Clear();
            #endregion

            Dictionary<Viewport, Dictionary<string, Dictionary<string, List<Pipe>>>> wrong_groupConnectedPipesWithOneHeightInView3D = new Dictionary<Viewport, Dictionary<string, Dictionary<string, List<Pipe>>>>();
            #region b.5 Фильтрация трубопроводов по отсутствию на них высотных отметок (wrong_groupConnectedPipesWithOneHeightInView3D)


            Dictionary<Viewport, List<ElementId>> ref_spotdimensionsInViewports = new Dictionary<Viewport, List<ElementId>>();
            // поиск 
            foreach (var viewport in spotdimensionsInViewports)
            {
                ref_spotdimensionsInViewports.Add(viewport.Key, new List<ElementId>());
                foreach (var spotdimension in viewport.Value)
                {
                    if (spotdimension is SpotDimension)
                    {
                        foreach (Reference ref_spot in spotdimension.References)
                        {
                            ref_spotdimensionsInViewports[viewport.Key].Add(ref_spot.ElementId);

                        }
                    }
                }
            }

            // создать поиск по маркам,у которых есть значение высоты
            foreach (var viewport in tagsInViewports)
            {
                if (!ref_spotdimensionsInViewports.ContainsKey(viewport.Key)) ref_spotdimensionsInViewports.Add(viewport.Key, new List<ElementId>());
                foreach (var tag in viewport.Value)
                {
                    string[] texts = tag.TagText.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                    foreach (var text in texts)
                    {
                        if (IsCheckHeightFormat(text))
                        {
                            foreach (Reference ref_tag in tag.GetTaggedReferences())
                            {
                                ref_spotdimensionsInViewports[viewport.Key].Add(ref_tag.ElementId);
                            }
                        }
                    }


                }
            }

            foreach (var view3d in groupConnectedParallelPipesWithOneHeightInView3D)
            {
                GC.Collect();      // Принудительный запуск GC
                GC.WaitForPendingFinalizers(); // Ждем завершения финализаторов
                GC.Collect();      // Повторно вызываем GC (иногда помогает)
                Thread.Sleep(50);  // Даем немного времени системе освободить память
                foreach (var height in view3d.Value)
                {
                    foreach (var group in height.Value)
                    {
                        bool flag = false;
                        foreach (var pipe in group.Value)
                        {
                            if (!ref_spotdimensionsInViewports[view3d.Key].Contains(pipe.Id)) // не содержится ID трубы в списке ID ссылок отметок
                            {
                                //if (pipe.Id.IntegerValue == 1266812) TaskDialog.Show("LOL","Не Нашел" + "\n" + doc.GetElement(view3d.Key.ViewId).Name);

                                Queue<Connector> queue = new Queue<Connector>(); // Очередь для BFS
                                HashSet<int> list_fit = new HashSet<int>(); // Храним ID фиттингов для быстрого поиска

                                // Добавляем все соединители основной трубы в очередь
                                foreach (Connector connector in pipe.ConnectorManager.Connectors)
                                {
                                    queue.Enqueue(connector);
                                }

                                // BFS: обходим все фиттинги
                                while (queue.Count > 0)
                                {
                                    Connector currentConnector = queue.Dequeue();

                                    foreach (Connector connectedConnector in currentConnector.AllRefs)
                                    {
                                        if (connectedConnector.Owner is FamilyInstance fitting)
                                        {
                                            int fittingId = fitting.Id.IntegerValue;

                                            if (ref_spotdimensionsInViewports[view3d.Key].Contains(connectedConnector.Owner.Id))
                                            {
                                                flag = true;
                                                break;
                                            }

                                            // Если фиттинг уже обработан, пропускаем
                                            if (list_fit.Contains(fittingId)) continue;



                                            list_fit.Add(fittingId); // Добавляем фиттинг в список обработанных

                                            // Добавляем все соединения этого фиттинга в очередь
                                            foreach (Connector conn in fitting.MEPModel.ConnectorManager.Connectors)
                                            {
                                                queue.Enqueue(conn);
                                            }
                                        }
                                    }
                                    if (flag) break;
                                }

                                /*foreach (Connector connector in pipe.ConnectorManager.Connectors) // смотрим каждый connector
                                {
                                    foreach (Connector fitting in connector.AllRefs) // получаем каждый фиттинг, присоединенный к к трубе
                                    {
                                        if (fitting.Owner is FamilyInstance) // проверка, что фиттинг и есть фиттинг
                                        {
                                            if (!ref_spotdimensionsInViewports[view3d.Key].Contains(fitting.Owner.Id)) continue; 
                                            else
                                            {
                                                flag = true;
                                                break;
                                            }
                                        }
                                    }
                                    if (flag) break;

                                }*/
                                if (flag) break;
                                continue;
                            }
                            else
                            {
                                //if (pipe.Id.IntegerValue == 1266812) TaskDialog.Show("LOL", "Нашел" + "\n" + doc.GetElement(view3d.Key.ViewId).Name);
                                flag = true;
                                break;
                            }
                        }
                        if (flag)
                        {
                            continue;
                        }
                        else
                        {
                            if (!wrong_groupConnectedPipesWithOneHeightInView3D.ContainsKey(view3d.Key)) wrong_groupConnectedPipesWithOneHeightInView3D.Add(view3d.Key, new Dictionary<string, Dictionary<string, List<Pipe>>>());
                            if (!wrong_groupConnectedPipesWithOneHeightInView3D[view3d.Key].ContainsKey(height.Key)) wrong_groupConnectedPipesWithOneHeightInView3D[view3d.Key].Add(height.Key, new Dictionary<string, List<Pipe>>());
                            if (!wrong_groupConnectedPipesWithOneHeightInView3D[view3d.Key][height.Key].ContainsKey(group.Key)) wrong_groupConnectedPipesWithOneHeightInView3D[view3d.Key][height.Key].Add(group.Key, new List<Pipe>());
                            foreach (var pipe in group.Value)
                            {
                                //if (pipe.Id.IntegerValue == 1266812) { TaskDialog.Show("LOL", "Добавил" + "\n" + doc.GetElement(view3d.Key.ViewId).Name); return Result.Succeeded; }
                                wrong_groupConnectedPipesWithOneHeightInView3D[view3d.Key][height.Key][group.Key].Add(pipe);
                            }
                        }
                    }
                }
            }
            groupConnectedParallelPipesWithOneHeightInView3D.Clear(); // очистка памяти
            /*string checking_3 = "";

            foreach (var view3d in correct_groupConnectedPipesWithOneHeightInView3D)
            {
                checking_3 += view3d.Key.Name + "\n";
                foreach (var height in view3d.Value)
                {
                    checking_3 += "Высота " + height.Key + "\n";
                    foreach (var group in height.Value)
                    {
                        checking_3 += group.Key + " ";
                        foreach (var pipe in group.Value)
                        {
                            //if (pipe.Id.IntegerValue == 655580 || pipe.Id.IntegerValue == 669936) TaskDialog.Show("LOL", " Нашел! " + pipe.Id.IntegerValue);
                            checking_3 += pipe.Id + ", ";
                            if (pipe.Id.IntegerValue == 669879 || pipe.Id.IntegerValue == 655497) TaskDialog.Show("LOL", "Содержит");
                        }
                        checking_3 += "\n";
                    }
                    checking_3 += "\n";
                }
                checking_3 += "\n";
            }

            TaskDialog.Show("Проверка_3_ошибки", checking_3);*/

            #endregion

            #endregion
            //TaskDialog.Show("Высота", "Стоп время высоты");

            #region a (Новый вариант) Логика фильрации соосных трубопроводов по размерам (В будущем проапгрейдить для разрезов  и с прямоугольными трубопроводами)
            // словарь хранения соосных труб на определенном видовом плане на определенном листе
            // Ключ - Видовой план на листе, {Значение (Ключ - координаты трубы, Значение{трубопроводы})}
            Dictionary<Viewport, Dictionary<string, List<Pipe>>> parallelPipesInViewplan = new Dictionary<Viewport, Dictionary<string, List<Pipe>>>();

            #region a.1 поиск круглых труб на каждом плане и группировка по X или Y (В будущем проапгрейдить для разрезов  и с прямоугольными трубопроводами)

            foreach (var viewport in ViewportsInSheets) // поиск вьюпортов на каждом листе
            {
                foreach (var viewplane in viewport.Value) // поиск видовых планов
                {
                    if (doc.GetElement(viewplane.ViewId) is ViewPlan)// проверка, что вьюпорт это план
                    {
                        Dictionary<string, List<Pipe>> pipesParallel = new Dictionary<string, List<Pipe>>(); // словарь хранения параллельных и с общей координатой трубопроводов 
                        // Поиск труб по X или Y
                        foreach (var pipe in pipesInViewports[viewplane]) // поиск труб на определенном видовом плане
                        {
                            LocationCurve loccurve = pipe.Location as LocationCurve;
                            Curve curve = loccurve.Curve;
                            XYZ startpoint = curve.GetEndPoint(0);
                            XYZ endpoint = curve.GetEndPoint(1);
                            // ПЕРЕДЕЛАТЬ!
                            if ((Math.Round(startpoint.X, 9) == Math.Round(endpoint.X, 9))
                                && (pipe.get_Parameter(BuiltInParameter.RBS_START_OFFSET_PARAM).AsValueString() == pipe.get_Parameter(BuiltInParameter.RBS_END_OFFSET_PARAM).AsValueString()))
                            {
                                string paralleppipe = "Группа по X = " + Convert.ToString(Math.Round(startpoint.X, 3));
                                if (!pipesParallel.ContainsKey(paralleppipe)) // нет ли данного ключа в данном словаре
                                {
                                    pipesParallel.Add(paralleppipe, new List<Pipe>());
                                }
                                pipesParallel[paralleppipe].Add(pipe);
                            }
                            else if (((Math.Round(startpoint.Y, 9) == Math.Round(endpoint.Y, 9))
                                && (pipe.get_Parameter(BuiltInParameter.RBS_START_OFFSET_PARAM).AsValueString() == pipe.get_Parameter(BuiltInParameter.RBS_END_OFFSET_PARAM).AsValueString())))
                            {
                                string paralleppipe = "Группа по Y = " + Convert.ToString(Math.Round(startpoint.Y, 3));
                                if (!pipesParallel.ContainsKey(paralleppipe)) // нет ли данного ключа в данном словаре
                                {
                                    pipesParallel.Add(paralleppipe, new List<Pipe>());
                                }
                                pipesParallel[paralleppipe].Add(pipe);

                            }
                        }
                        // Поиск труб по Z
                        foreach (var pipe in pipesInViewports[viewplane]) // поиск труб на определенном видовом плане
                        {
                            LocationCurve loccurve = pipe.Location as LocationCurve;
                            Curve curve = loccurve.Curve;
                            XYZ startpoint = curve.GetEndPoint(0);
                            XYZ endpoint = curve.GetEndPoint(1);
                            if ((Math.Round(startpoint.Z, 9) != Math.Round(endpoint.Z, 9)))
                            {
                                if (pipesParallel.ContainsKey("Группа по X = " + Convert.ToString(Math.Round(startpoint.X, 3))))
                                {
                                    pipesParallel["Группа по X = " + Convert.ToString(Math.Round(startpoint.X, 3))].Add(pipe);
                                }
                                if (pipesParallel.ContainsKey("Группа по Y = " + Convert.ToString(Math.Round(startpoint.Y, 3))))
                                {
                                    pipesParallel["Группа по Y = " + Convert.ToString(Math.Round(startpoint.Y, 3))].Add(pipe);
                                }
                            }
                        }
                        parallelPipesInViewplan.Add(viewplane, pipesParallel); // сохранение в parallelPipesInViewplan группы трубопроводов по параллельности на определенном вьюпорте(вьюплане)
                    }
                }
            }

            /*string str_1 = "";
            foreach (var viewplan in parallelPipesInViewplan)
            {
                str_1 = viewplan.Key.Name + "\n";
                foreach (var group in viewplan.Value)
                {
                    str_1 += group.Key + "\n";
                    foreach (var pipe in group.Value)
                    {
                        str_1 += pipe.Id + ", ";
                    }
                    str_1 += "\n";
                }
            }
            TaskDialog.Show("Проверка_соосность", str_1);*/
            #endregion


            Dictionary<Viewport, Dictionary<string, Dictionary<string, List<Pipe>>>> groupConnectedParallelPipesInViewplan = new Dictionary<Viewport, Dictionary<string, Dictionary<string, List<Pipe>>>>();
            #region  a.2 группировка труб по соседству(соединению) с главной трубой
            // словарь хранения групп трубопроводов по соединению одной высоты на определенном 3D-виде на определенном листе
            // Ключ - план на листе, { Значение (Ключ - группа по координатам, Значение { Ключ - группа, Значение {трубопроводы} })}

            foreach (var viewplan in parallelPipesInViewplan) // Перебираем каждый план
            {
                GC.Collect();      // Принудительный запуск GC
                GC.WaitForPendingFinalizers(); // Ждем завершения финализаторов
                GC.Collect();      // Повторно вызываем GC (иногда помогает)
                Thread.Sleep(50);  // Даем немного времени системе освободить память

                int i = 0;
                string group = "Группа " + i + ":";

                foreach (var group_XY in viewplan.Value) // Перебираем группы труб по соосности
                {
                    i = 1;

                    foreach (var main_pipe in group_XY.Value) // Берем каждую главную трубу
                    {
                        group = "Группа " + i + ":";

                        HashSet<int> list_fit = new HashSet<int>(); // Храним ID фиттингов для быстрого поиска
                        Queue<Connector> queue = new Queue<Connector>(); // Очередь для BFS

                        // Добавляем все соединители основной трубы в очередь
                        foreach (Connector connector in main_pipe.ConnectorManager.Connectors)
                        {
                            queue.Enqueue(connector);
                        }

                        // BFS: обходим все фиттинги
                        while (queue.Count > 0)
                        {
                            Connector currentConnector = queue.Dequeue();

                            foreach (Connector connectedConnector in currentConnector.AllRefs)
                            {
                                if (connectedConnector.Owner is FamilyInstance fitting)
                                {
                                    int fittingId = fitting.Id.IntegerValue;

                                    // Если фиттинг уже обработан, пропускаем
                                    if (list_fit.Contains(fittingId)) continue;

                                    list_fit.Add(fittingId); // Добавляем фиттинг в список обработанных

                                    // Добавляем все соединения этого фиттинга в очередь
                                    foreach (Connector conn in fitting.MEPModel.ConnectorManager.Connectors)
                                    {
                                        queue.Enqueue(conn);
                                    }
                                }
                            }
                        }

                        // Проверяем все соседние трубы
                        foreach (var con_pipe in group_XY.Value)
                        {
                            if (con_pipe == main_pipe) // Если это та же труба, просто добавляем в группу
                            {
                                AddPipeToDictionaryParallels(viewplan.Key, group_XY.Key, group, main_pipe);
                                continue;
                            }

                            // Проверяем, соединена ли труба через один из найденных фиттингов
                            bool isConnected = con_pipe.ConnectorManager.Connectors
                                .Cast<Connector>()
                                .SelectMany(conn => conn.AllRefs.Cast<Connector>())
                                .Any(connected => connected.Owner is FamilyInstance fit && list_fit.Contains(fit.Id.IntegerValue));

                            if (!isConnected)
                            {
                                isConnected = ArePipeEndsCloseEnough(main_pipe, con_pipe);
                            }

                            if (isConnected)
                            {
                                AddPipeToDictionaryParallels(viewplan.Key, group_XY.Key, group, main_pipe);
                                groupConnectedParallelPipesInViewplan[viewplan.Key][group_XY.Key][group].Add(con_pipe);
                            }
                        }
                        i++;
                    }
                }
            }

            /*string checking_1 = "";

            foreach (var viewplan in groupConnectedParallelPipesInViewplan)
            {
                checking_1 += doc.GetElement(viewplan.Key.ViewId).Name + "\n";
                foreach (var group_XY in viewplan.Value)
                {
                    checking_1 += "Группа_XY: " + group_XY.Key + "\n";
                    foreach (var group in group_XY.Value)
                    {
                        checking_1 += group.Key + " ";
                        foreach(var pipe in group.Value)
                        {
                            checking_1 += pipe.Id + ", ";
                        }
                        checking_1 += "\n";
                    }
                    checking_1 += "\n";
                }
                checking_1 += "\n";
            }

            TaskDialog.Show("Проверка", checking_1);*/

            #endregion

            Dictionary<Viewport, Dictionary<string, Dictionary<string, List<Pipe>>>> new_groupConnectedParallelPipesInViewplan = new Dictionary<Viewport, Dictionary<string, Dictionary<string, List<Pipe>>>>();
            #region a.3 объединение групп труб по соседству(соединению) и получение группы по соосности
            // словарь хранения группы трубопроводов по одной высоте, которые присоединены
            //Dictionary<Viewport, Dictionary<double, Dictionary<string, List<Pipe>>>> new_groupConnectedPipesWithOneHeightInView3D = new Dictionary<Viewport, Dictionary<double, Dictionary<string, List<Pipe>>>>();
            string my_group_XY = "";
            foreach (var view in groupConnectedParallelPipesInViewplan) // смотрим каждый вид
            {
                GC.Collect();      // Принудительный запуск GC
                GC.WaitForPendingFinalizers(); // Ждем завершения финализаторов
                GC.Collect();      // Повторно вызываем GC (иногда помогает)
                Thread.Sleep(50);  // Даем немного времени системе освободить память
                foreach (var parallel in view.Value) // смотрим каждую высоту на определнном 3d виде
                {
                    int cor = 1;
                    int x = 1;
                    my_group_XY = "Группа " + x + ":";
                    List<int> deactivate_iterator = new List<int>();// деактивированные итераторы
                    //Dictionary<String, List<Pipe>> group_pipes = new Dictionary<String, List<Pipe>>(); // группа сохранения труб
                    Dictionary<int, string> iterator_group = new Dictionary<int, string>();


                    foreach (var group_i in parallel.Value)
                    {
                        iterator_group.Add(cor, group_i.Key);
                        cor++;
                    }


                    foreach (var iter in iterator_group)
                    {
                        my_group_XY = "Группа " + x + ":";
                        if (deactivate_iterator.Contains(iter.Key))
                        {
                            continue;
                        }

                        for (int i = 1; i <= iterator_group.Count; i++)
                        {

                            if (deactivate_iterator.Contains(i))
                            {
                                continue;
                            }

                            if (!new_groupConnectedParallelPipesInViewplan.ContainsKey(view.Key)) new_groupConnectedParallelPipesInViewplan.Add(view.Key, new Dictionary<string, Dictionary<string, List<Pipe>>>());
                            if (!new_groupConnectedParallelPipesInViewplan[view.Key].ContainsKey(parallel.Key)) new_groupConnectedParallelPipesInViewplan[view.Key].Add(parallel.Key, new Dictionary<string, List<Pipe>>());
                            if (!new_groupConnectedParallelPipesInViewplan[view.Key][parallel.Key].ContainsKey(my_group_XY)) new_groupConnectedParallelPipesInViewplan[view.Key][parallel.Key].Add(my_group_XY, new List<Pipe>());

                            if (new_groupConnectedParallelPipesInViewplan[view.Key][parallel.Key][my_group_XY].Count == 0)
                            {
                                new_groupConnectedParallelPipesInViewplan[view.Key][parallel.Key][my_group_XY].AddRange(groupConnectedParallelPipesInViewplan[view.Key][parallel.Key][iterator_group[i]]);
                                deactivate_iterator.Add(i);
                                i = 1;
                            }

                            else
                            {
                                foreach (var contain in groupConnectedParallelPipesInViewplan[view.Key][parallel.Key][iterator_group[i]])
                                {
                                    if (new_groupConnectedParallelPipesInViewplan[view.Key][parallel.Key][my_group_XY].Contains(contain))
                                    {
                                        new_groupConnectedParallelPipesInViewplan[view.Key][parallel.Key][my_group_XY] = new_groupConnectedParallelPipesInViewplan[view.Key][parallel.Key][my_group_XY]
                                                                                .Union(groupConnectedParallelPipesInViewplan[view.Key][parallel.Key][iterator_group[i]])
                                                                                .ToList();

                                        deactivate_iterator.Add(i);

                                        i = 1;
                                        break;
                                    }
                                }
                            }

                        }
                        x++;
                    }
                }
            }


            /*string checking_2 = "";

            foreach (var viewplan in new_groupConnectedParallelPipesInViewplan)
            {
                checking_2 += doc.GetElement(viewplan.Key.ViewId).Name + "\n";
                foreach (var group_XY in viewplan.Value)
                {
                    checking_2 += "Группа_XYZ " + group_XY.Key + "\n";
                    foreach (var group in group_XY.Value)
                    {
                        checking_2 += group.Key + " ";
                        foreach (var pipe in group.Value)
                        {
                            checking_2 += pipe.Id + ", ";
                        }
                        checking_2 += "\n";
                    }
                    checking_2 += "\n";
                }
                checking_2 += "\n";
            }

            TaskDialog.Show("Проверка", checking_2);*/

            #endregion

            #region a.4 Группы по XY переделываем в нумерованный список групп
            Dictionary<Viewport, Dictionary<string, List<ElementId>>> groupedPipesInViewportsByConnectedParallel = new Dictionary<Viewport, Dictionary<string, List<ElementId>>>();
            int d = 1;
            string group_dim = "";
            foreach (var viewport in new_groupConnectedParallelPipesInViewplan) // смотрим каждый вьюпорт в 
            {
                groupedPipesInViewportsByConnectedParallel.Add(viewport.Key, new Dictionary<string, List<ElementId>>()); // создаем новый вьюпорт в new_groupConnectedPipesByDimensionsInViewport
                foreach (var group_XY in viewport.Value) // смотрим группу по XY (то есть трубы расположенные на одной оси (X или Y))
                {
                    foreach (var group in group_XY.Value) // смотрим каждую группу труб (сгруппированные по соосности) внутри группы XY
                    {
                        group_dim = "Группа " + d + ": ";
                        groupedPipesInViewportsByConnectedParallel[viewport.Key].Add(group_dim, new List<ElementId>());
                        foreach (var pipe in group.Value) // смотрим каждую трубу внутри группы труб(сгруппированные по соосности)
                        {
                            groupedPipesInViewportsByConnectedParallel[viewport.Key][group_dim].Add(pipe.Id);
                        }
                        d++;
                    }
                }
                d = 1;
            }

            /*string LOL = "";
            foreach (var viewport in groupedPipesInViewportsByConnectedParallel)
            {
                LOL += doc.GetElement(viewport.Key.ViewId).Name + "\n";
                foreach (var group in viewport.Value)
                {
                    LOL += group.Key;
                    foreach(var pipeID in group.Value)
                    {
                        LOL += pipeID + ", ";
                    }
                    LOL += "\n";
                }
                LOL += "\n";
            }
            TaskDialog.Show("До изменений ", LOL);*/

            #endregion

            #region a.5 Поиск труб, у которых нет никаких привязок к размерам, отдельная группировка данных труб (pipes_without_dimensions)
            Dictionary<Viewport, Dictionary<string, List<ElementId>>> pipes_without_dimensions = new Dictionary<Viewport, Dictionary<string, List<ElementId>>>();// словарь трубопроводов, у которых нет каких-либо привязок к размерам
            List<Dimension> used_dimenions = new List<Dimension>();
            List<ElementId> pipes_iterations = new List<ElementId>();

            List<string> groupsToRemove = new List<string>();

            foreach (var viewport in groupedPipesInViewportsByConnectedParallel) // каждый вьюпорт
            {
                bool flag = false;
                string my_group_1 = "";
                int i = 1;

                foreach (var group in viewport.Value) // каждую группу внутри вьюпорта
                {
                    flag = false;
                    foreach (var pipeID in group.Value) // каждую трубу в определенной группе
                    {
                        foreach (var dim in dimensionsInViewports[viewport.Key]) // смотрим каждый размер внутри вьюпорта
                        {
                            foreach (Reference ref_dim in dim.References) // смотрим ссылки для определенного размера
                            {
                                if (ref_dim.ElementId == pipeID) // если ссылка размера совпадает с ID трубы
                                {
                                    flag = true;
                                    break;
                                }
                            }
                            if (flag) break;
                        }
                        if (flag) break;
                    }

                    if (!flag) // если для данной группы трубы не нашелся размер
                    {
                        groupsToRemove.Add(group.Key); // Добавляем ключ группы в список для удаления

                        my_group_1 = "Группа " + i + ":";
                        if (!pipes_without_dimensions.ContainsKey(viewport.Key))
                            pipes_without_dimensions.Add(viewport.Key, new Dictionary<string, List<ElementId>>());

                        pipes_iterations.Clear(); // Очищаем список перед добавлением новых элементов
                        foreach (var pipeID_group in group.Value) // добавляем группу трубопроводов
                        {
                            pipes_iterations.Add(pipeID_group);
                        }

                        if (!pipes_without_dimensions.ContainsKey(viewport.Key))
                            pipes_without_dimensions.Add(viewport.Key, new Dictionary<string, List<ElementId>>());

                        // Гарантируем уникальность ключа (группы)
                        while (pipes_without_dimensions[viewport.Key].ContainsKey(my_group_1))
                        {
                            i++; // Увеличиваем индекс, чтобы создать уникальное имя группы
                            my_group_1 = "Группа " + i + ":";
                        }

                        // Теперь my_group_1 точно уникален, добавляем новую группу
                        pipes_without_dimensions[viewport.Key].Add(my_group_1, new List<ElementId>(pipes_iterations));
                    }
                }

                // Удаляем группы после завершения итерации
                foreach (var groupKey in groupsToRemove)
                {
                    groupedPipesInViewportsByConnectedParallel[viewport.Key].Remove(groupKey);
                }
                groupsToRemove.Clear(); // Очищаем список удаляемых групп перед следующей итерацией
            }

            //проверка groupedPipesInViewportsByConnectedParallel
            /*string chiki = "";
            foreach (var viewport in groupedPipesInViewportsByConnectedParallel)
            {
                chiki += doc.GetElement(viewport.Key.ViewId).Name + "\n";
                foreach (var group in viewport.Value)
                {
                    chiki += group.Key ;
                    foreach (var pipeID in group.Value)
                    {
                        chiki += pipeID + ", ";
                    }
                    chiki += "\n";
                }
                chiki += "\n";
            }

            TaskDialog.Show("После изменений",chiki);*/

            //проверка pipes_without_dimensions
            /*string chiki_1 = "";
            foreach (var viewport in pipes_without_dimensions)
            {
                chiki_1 += doc.GetElement(viewport.Key.ViewId).Name + "\n";
                foreach (var group in viewport.Value)
                {
                    chiki_1 += group.Key;
                    foreach (var pipeID in group.Value)
                    {
                        chiki_1 += pipeID + ", ";
                    }
                    chiki_1 += "\n";
                }
                chiki_1 += "\n";
            }

            TaskDialog.Show("pipes_without_dimensions", chiki_1);*/

            #endregion

            #region a.6 объединение трубопроводов по размеру (Поиск труб и объединение в группу, имеющих привязку к размеру)
            Dictionary<Viewport, Dictionary<string, List<ElementId>>> mergedGroups = new Dictionary<Viewport, Dictionary<string, List<ElementId>>>();

            foreach (var viewport in groupedPipesInViewportsByConnectedParallel) // Обрабатываем каждый вьюпорт
            {
                Dictionary<ElementId, HashSet<ElementId>> pipeGraph = new Dictionary<ElementId, HashSet<ElementId>>();
                HashSet<ElementId> allPipes = new HashSet<ElementId>();

                // Строим граф: соединяем трубы, если у них есть общий размер
                foreach (var dimension in dimensionsInViewports[viewport.Key])
                {
                    List<ElementId> pipesInDimension = new List<ElementId>();

                    foreach (Reference reference in dimension.References)
                    {
                        pipesInDimension.Add(reference.ElementId);
                        allPipes.Add(reference.ElementId);
                    }

                    // Связываем трубы между собой
                    for (int i = 0; i < pipesInDimension.Count; i++)
                    {
                        for (int j = i + 1; j < pipesInDimension.Count; j++)
                        {
                            if (!pipeGraph.ContainsKey(pipesInDimension[i]))
                                pipeGraph[pipesInDimension[i]] = new HashSet<ElementId>();

                            if (!pipeGraph.ContainsKey(pipesInDimension[j]))
                                pipeGraph[pipesInDimension[j]] = new HashSet<ElementId>();

                            pipeGraph[pipesInDimension[i]].Add(pipesInDimension[j]);
                            pipeGraph[pipesInDimension[j]].Add(pipesInDimension[i]);
                        }
                    }
                }

                // Добавляем трубы из `groupedPipesInViewportsByConnectedParallel`
                foreach (var group in viewport.Value)
                {
                    List<ElementId> groupPipes = group.Value;
                    foreach (ElementId pipe in groupPipes)
                    {
                        if (!pipeGraph.ContainsKey(pipe))
                            pipeGraph[pipe] = new HashSet<ElementId>();

                        allPipes.Add(pipe);
                    }

                    // Связываем трубы внутри своей исходной группы
                    for (int i = 0; i < groupPipes.Count; i++)
                    {
                        for (int j = i + 1; j < groupPipes.Count; j++)
                        {
                            pipeGraph[groupPipes[i]].Add(groupPipes[j]);
                            pipeGraph[groupPipes[j]].Add(groupPipes[i]);
                        }
                    }
                }

                // Находим компоненты связности (группы труб)
                HashSet<ElementId> visited = new HashSet<ElementId>();
                int groupIndex = 1;

                foreach (ElementId pipe in allPipes)
                {
                    if (visited.Contains(pipe)) continue;

                    // BFS или DFS для поиска всех связанных труб
                    Queue<ElementId> queue = new Queue<ElementId>();
                    List<ElementId> currentGroup = new List<ElementId>();
                    queue.Enqueue(pipe);
                    visited.Add(pipe);

                    while (queue.Count > 0)
                    {
                        ElementId current = queue.Dequeue();
                        currentGroup.Add(current);

                        if (pipeGraph.ContainsKey(current))
                        {
                            foreach (ElementId neighbor in pipeGraph[current])
                            {
                                if (!visited.Contains(neighbor))
                                {
                                    visited.Add(neighbor);
                                    queue.Enqueue(neighbor);
                                }
                            }
                        }
                    }

                    // Сохраняем найденную группу труб
                    string groupName = "Группа " + groupIndex++;
                    if (!mergedGroups.ContainsKey(viewport.Key))
                        mergedGroups[viewport.Key] = new Dictionary<string, List<ElementId>>();

                    mergedGroups[viewport.Key][groupName] = currentGroup;
                }
            }

            // проверка
            /*foreach (var viewport in mergedGroups)
            {
                string output = $"Вьюпорт {doc.GetElement(viewport.Key.ViewId).Name}:\n";

                foreach (var group in viewport.Value)
                {
                    output += $"{group.Key}: {string.Join(", ", group.Value.Select(pipe => pipe.IntegerValue))}\n";
                }

                TaskDialog.Show("Объединённые группы труб", output);
            }*/

            #endregion

            #region a.7 "Неправильные трубопроводы"(Поиск группы труб с размерами, не имеющих привязки к стене или оси)(invalidgroups)
            Dictionary<Viewport, Dictionary<string, List<ElementId>>> invalidGroups = new Dictionary<Viewport, Dictionary<string, List<ElementId>>>();

            foreach (var viewport in mergedGroups) // Перебираем все вьюпорты
            {
                //Dictionary<Grid, (XYZ, XYZ)> grids = new Dictionary<Grid, (XYZ, XYZ)>(); // словарь хранения оси и координат оси
                Dictionary<Grid, (double, bool)> grids = new Dictionary<Grid, (double, bool)>(); // словарь хранения оси и координат оси
                var filter_grids = new FilteredElementCollector(doc, viewport.Key.ViewId).OfClass(typeof(Grid)).Cast<Grid>().ToList();
                foreach (var grid in filter_grids)
                {
                    Curve curve_grid = grid.Curve; // Смотрим Curve оси
                    XYZ first_point = curve_grid.GetEndPoint(0); // получаем координаты первой точки оси
                    XYZ second_point = curve_grid.GetEndPoint(1); // получаем координаты второй точки оси

                    if (Math.Round(first_point.X, 9) == Math.Round(second_point.X, 9)) // ось напрвлена по оси X
                    {
                        grids.Add(grid, (first_point.X, false)); // добавляем ось по оси X
                    }
                    else if (Math.Round(first_point.Y, 9) == Math.Round(second_point.Y, 9)) // ось напрвлена по оси Y
                    {
                        grids.Add(grid, (first_point.Y, true)); // добавляем ось по оси Y
                    }
                }



                foreach (var group in viewport.Value) // Перебираем группы труб
                {
                    List<ElementId> pipes = group.Value;
                    bool hasNonPipeElements = false; // иммется ли элемент, который не является трубой

                    // Проверяем, есть ли в группе элементы, которые не являются трубами
                    foreach (ElementId elemId in pipes)
                    {
                        bool IsUsedgrid = false; // использована ли ось?

                        foreach (var grid in grids) // смотри каждую ось
                        {
                            Element elem = doc.GetElement(elemId); // Получаем элемент из Revit
                            if (!(elem is Pipe)) // Если элемент НЕ труба
                            {
                                hasNonPipeElements = true;
                                break;
                            }

                            Pipe pipe = doc.GetElement(elemId) as Pipe; // получаем по ID трубу
                            LocationCurve pipe_loc = pipe.Location as LocationCurve;
                            Curve pipe_curve = pipe_loc.Curve;
                            XYZ start_point = pipe_curve.GetEndPoint(0);
                            XYZ end_point = pipe_curve.GetEndPoint(1);

                            if (Math.Round(start_point.X, 9) == Math.Round(end_point.X, 9)) // труба напрвлена по оси X
                            {
                                //if ((Math.Round(grid.Value.Item1, 9) == Math.Round(start_point.X,9)) && (grid.Value.Item2 == false))
                                if (grid.Value.Item1 <= start_point.X + 0.0164041994751
                                    &&
                                   grid.Value.Item1 >= start_point.X - 0.0164041994751
                                   &&
                                   (grid.Value.Item2 == false))
                                {
                                    IsUsedgrid = true;
                                    break;
                                }
                            }
                            else if (Math.Round(start_point.Y, 9) == Math.Round(end_point.Y, 9)) // труба напрвлена по оси Y
                            {
                                if (grid.Value.Item1 <= start_point.Y + 0.0164041994751
                                    &&
                                   grid.Value.Item1 >= start_point.Y - 0.0164041994751
                                   &&
                                   (grid.Value.Item2 == true))
                                {
                                    IsUsedgrid = true;
                                    break;
                                }
                            }
                        }

                        if (IsUsedgrid)
                        {
                            hasNonPipeElements = true;
                            break;
                        }
                    }

                    // Если в группе только трубы – добавляем в invalidGroups
                    if (!hasNonPipeElements)
                    {
                        if (!invalidGroups.ContainsKey(viewport.Key))
                            invalidGroups[viewport.Key] = new Dictionary<string, List<ElementId>>();

                        invalidGroups[viewport.Key][group.Key] = new List<ElementId>(pipes);
                    }
                }
            }

            /*foreach (var viewport in invalidGroups)
            {
                string output = $"Лист: {doc.GetElement(viewport.Key.SheetId).Name}\nВьюпорт {doc.GetElement(viewport.Key.ViewId).Name}:\n";

                foreach (var group in viewport.Value)
                {
                    output += $"{group.Key}: {string.Join(", ", group.Value.Select(pipe => pipe.IntegerValue))}\n";
                }

                TaskDialog.Show("Неправильные", output);
            }*/
            #endregion

            #endregion

            //TaskDialog.Show("Размеры", "Стоп время размеры");
            #region с.(Новый вариант) Логика фильтрации трубопроводов по маркам (делаем пока по мощности, в будущем сделать апгрейд)
            //TaskDialog.Show("Марки", "Стоп время проверка марок");
            #region c.1 Сбор всех трубопроводов на каждом вьюпорте
            // Словарь хранения трубопроводов с одинаковой тепловой мощностью на каждом вьюпорте
            // Dictionary<Ключ - вьюпорт, Значение - Dictionary <Ключ - группа по мощности, Значение List<трубопроводы по мощности>>>
            Dictionary<Viewport, Dictionary<string, List<Pipe>>> groupPipesbyWattInViewport = new Dictionary<Viewport, Dictionary<string, List<Pipe>>>();

            foreach (var viewport in pipesInViewports)
            {
                string group = "Группа: ";
                if (doc.GetElement(viewport.Key.ViewId) is View3D
                    || doc.GetElement(viewport.Key.ViewId) is ViewPlan
                    || doc.GetElement(viewport.Key.ViewId) is ViewSection)
                {
                    /*Autodesk.Revit.DB.View view = doc.GetElement(viewport.Key.ViewId) as Autodesk.Revit.DB.View;
                    if (view.CropBoxActive)
                    {
                        BoundingBoxXYZ cropBox = null;
                        // ищем cropbox(правильный) название которого совпадает с названием вида в вюьпорте
                        string str_view = doc.GetElement(viewport.Key.ViewId).Name;
                        if (view is View3D)
                        {
                            var filter_cropbox = new FilteredElementCollector(doc, view.Id).OfCategory(BuiltInCategory.OST_Cameras).Where(box => box.Name == str_view);
                            //TaskDialog.Show("LOL", str_view + "\n" + filter_cropbox.First().Name);
                            cropBox = filter_cropbox.First().get_BoundingBox(view);
                            
                        }
                        else if (view is ViewPlan)
                        {
                            var filter_cropbox = new FilteredElementCollector(doc, view.Id).OfCategory(BuiltInCategory.INVALID).Where(box => box.Name == str_view);
                            //TaskDialog.Show("LOL", str_view + "\n" + filter_cropbox.First().Name);
                            cropBox = filter_cropbox.First().get_BoundingBox(view);
                        }
                        double x_min = cropBox.get_Bounds(0).X;
                        double y_min = cropBox.get_Bounds(0).Y;
                        double x_max = cropBox.get_Bounds(1).X;
                        double y_max = cropBox.get_Bounds(1).Y;
                        //TaskDialog.Show("LOL", cropBox.get_Bounds(0).ToString());
                        Outline outline = new Outline(new XYZ (x_min, y_min, - 1000), new XYZ(x_max, y_max, 1000)); // принимает Active view BoundingBox
                        
                        //Outline outline = new Outline(new XYZ(0,0,0), new XYZ(100,100,100)); // тест
                        BoundingBoxIntersectsFilter cropFilter = new BoundingBoxIntersectsFilter(outline);
                        // Фильтр труб
                        var collector = new FilteredElementCollector(doc, view.Id)
                            .OfClass(typeof(Pipe))
                            .WherePasses(cropFilter).Cast<Pipe>().ToList();

                        string str_1 = view.Name + "\n";
                        str_1 += cropBox.Min + " " +  cropBox.Max + "\n";
                        foreach (var lol in collector)
                        {
                            str_1 += lol.Id + "\n";
                        }
                        TaskDialog.Show(view.Name,str_1);
                        groupPipesbyWattInViewport.Add(viewport.Key, GetGroupPipesInViewport(collector));
                    }
                    else
                    {
                        groupPipesbyWattInViewport.Add(viewport.Key, GetGroupPipesInViewport(viewport.Value)); // потом вернуть
                    }*/

                    //groupPipesbyWattInViewport.Add(viewport.Key, GetGroupPipesbyWattInViewport(viewport.Value)); // потом вернуть
                    groupPipesbyWattInViewport.Add(viewport.Key, new Dictionary<string, List<Pipe>>());
                    groupPipesbyWattInViewport[viewport.Key].Add(group, new List<Pipe>());
                    foreach (var pipe in viewport.Value)
                    {
                        groupPipesbyWattInViewport[viewport.Key][group].Add(pipe);
                    }
                }
            }

            /* string lol = "";
             foreach (var viewport in groupPipesbyWattInViewport)
             {
                 lol += doc.GetElement(viewport.Key.ViewId).Name + "\n";
                 foreach(var group in viewport.Value)
                 {
                     lol += group.Key;
                     foreach (var pipe in group.Value)
                     {
                         lol += pipe.Id + ", ";
                     }
                     lol += "\n";
                 }
                 lol += "\n";
             }
             TaskDialog.Show("LOL",lol);*/
            #endregion
            //TaskDialog.Show("Группировка всех трубопроводов на каждом вьюпорте по мощности", "Стоп время ГРуппировка всех трубопроводов на каждом вьюпорте по мощности");
            #region c.2 Группировка трубопроводов по соединенности (по соседству с главной тубой)


            Dictionary<Viewport, Dictionary<string, Dictionary<string, List<Pipe>>>> groupConnectedPipesWithOneWatt = new Dictionary<Viewport, Dictionary<string, Dictionary<string, List<Pipe>>>>();

            // (моя прелесть, надо узнать как работать с классами и LINQ)
            // словарь хранения групп трубопроводов по соединению одной высоты на определенном 3D-виде на определенном листе
            // Ключ - вид на листе, { Значение (Ключ - мощность, Значение { Ключ - группа, Значение {трубопроводы} })}
            //Dictionary<Viewport, Dictionary<double, Dictionary<string, List<Pipe>>>> groupConnectedPipesWithOneHeightInView3D = new Dictionary<Viewport, Dictionary<double, Dictionary<string, List<Pipe>>>>();

            foreach (var viewport in groupPipesbyWattInViewport) // Перебираем каждый план
            {
                int i = 0;
                string group = "Группа " + i + ":";
                //TaskDialog.Show("LOL", doc.GetElement(viewport.Key.ViewId).Name);
                //Thread.Sleep(1000);
                GC.Collect();      // Принудительный запуск GC
                GC.WaitForPendingFinalizers(); // Ждем завершения финализаторов
                GC.Collect();      // Повторно вызываем GC (иногда помогает)

                Thread.Sleep(50);  // Даем немного времени системе освободить память
                foreach (var watt in viewport.Value) // Перебираем группы труб по соосности
                {
                    i = 1;

                    foreach (var main_pipe in watt.Value) // Берем каждую главную трубу
                    {
                        int typeelbow = 0;
                        group = "Группа " + i + ":";

                        HashSet<int> list_fit = new HashSet<int>(); // Храним ID фиттингов для быстрого поиска
                        Queue<Connector> queue = new Queue<Connector>(); // Очередь для BFS

                        // Добавляем все соединители основной трубы в очередь
                        foreach (Connector connector in main_pipe.ConnectorManager.Connectors)
                        {
                            queue.Enqueue(connector);
                        }

                        // BFS: обходим все фиттинги
                        while (queue.Count > 0)
                        {
                            Connector currentConnector = queue.Dequeue();

                            foreach (Connector connectedConnector in currentConnector.AllRefs)
                            {
                                FamilyInstance fittingowner = connectedConnector.Owner as FamilyInstance;
                                typeelbow = 0;
                                if (fittingowner?.Symbol?.Family is Family famfitting)
                                {
                                    typeelbow = famfitting.get_Parameter(BuiltInParameter.FAMILY_CONTENT_PART_TYPE).AsInteger();
                                }
                                if (connectedConnector.Owner is FamilyInstance fitting && (typeelbow != 6 && typeelbow != 8 && typeelbow != 22 && typeelbow != 21))
                                {
                                    int fittingId = fitting.Id.IntegerValue;

                                    // Если фиттинг уже обработан, пропускаем
                                    if (list_fit.Contains(fittingId)) continue;

                                    list_fit.Add(fittingId); // Добавляем фиттинг в список обработанных

                                    // Добавляем все соединения этого фиттинга в очередь
                                    foreach (Connector conn in fitting.MEPModel.ConnectorManager.Connectors)
                                    {
                                        queue.Enqueue(conn);
                                    }
                                }
                            }
                        }

                        // Проверяем все соседние трубы
                        foreach (var con_pipe in watt.Value)
                        {
                            if (con_pipe == main_pipe) // Если это та же труба, просто добавляем в группу
                            {
                                AddPipeToDictionaryWatt(viewport.Key, watt.Key, group, main_pipe);
                                continue;
                            }

                            // Проверяем, соединена ли труба через один из найденных фиттингов
                            bool isConnected = con_pipe.ConnectorManager.Connectors
                                .Cast<Connector>()
                                .SelectMany(conn => conn.AllRefs.Cast<Connector>())
                                .Any(connected => connected.Owner is FamilyInstance fit && list_fit.Contains(fit.Id.IntegerValue));

                            if (!isConnected)
                            {
                                isConnected = ArePipeEndsCloseEnough(main_pipe, con_pipe);
                            }

                            if (isConnected)
                            {
                                AddPipeToDictionaryWatt(viewport.Key, watt.Key, group, main_pipe);
                                groupConnectedPipesWithOneWatt[viewport.Key][watt.Key][group].Add(con_pipe);
                            }
                        }
                        i++;
                    }
                }
            }

            #region мусор (но оставить на всякий случай)
            //foreach (var view in groupPipesbyWattInViewport) // смотрим, каждый вид
            //{
            //    //TaskDialog.Show("LOL", doc.GetElement(view.Key.ViewId).Name);
            //    int i = 0;
            //    string group = "Группа " + i + ":";
            //    //string param_main_pipe = "";
            //    //string coin_main_pipe = "";
            //    int typeelbow = 0;
            //    foreach (var watt in view.Value) // смотри каждую группу труб по мощности
            //    {
            //        i = 1;
            //        //group = "Группа " + i + ":";
            //        foreach (var main_pipe in watt.Value) // смотрим трубы по определенной мощности (берем первую трубу)
            //        {
            //            /*string param_main_pipe = "";
            //            Parameter main_param = main_pipe.LookupParameter("ADSK_Тепловая мощность");
            //            if (main_param != null)
            //            {
            //                param_main_pipe = main_param.AsValueString();
            //            }*/



            //            group = "Группа " + i + ":";
            //            ConnectorSet pipe_con_man = main_pipe.ConnectorManager.Connectors; // получаем список Connectors для главной трубы 
            //            List<ElementId> list_fit = new List<ElementId>(); // список хранения фиттингов

            //            foreach (Connector connector in pipe_con_man) // смотрим каждый connector
            //            {
            //                foreach (Connector fitting in connector.AllRefs) // получаем каждый фиттинг, присоединенный к к трубе
            //                {
            //                    FamilyInstance fittingowner = fitting.Owner as FamilyInstance;
            //                    typeelbow = 0;
            //                    if (fittingowner?.Symbol?.Family is Family famfitting)
            //                    {
            //                        typeelbow = famfitting.get_Parameter(BuiltInParameter.FAMILY_CONTENT_PART_TYPE).AsInteger();
            //                    }
            //                    if (fitting.Owner is FamilyInstance && (typeelbow != 6 && typeelbow != 8 && typeelbow != 22 && typeelbow != 21)) // проверка, что фиттинг и есть фиттинг и не является тройником, отводом и врезкой
            //                    {
            //                        list_fit.Add(fitting.Owner.Id);
            //                    }

            //                }
            //            }



            //            foreach (var con_pipe in watt.Value) // ищем трубу, присоединенную к Main_pipe 
            //            {
            //                /*Parameter con_param = main_pipe.LookupParameter("ADSK_Тепловая мощность");
            //                string param_coin_pipe = "";
            //                if (con_param != null)
            //                {
            //                    param_coin_pipe = con_param.AsValueString();
            //                }*/


            //                if (con_pipe == main_pipe)
            //                {
            //                    if (!groupConnectedPipesWithOneWatt.ContainsKey(view.Key)) groupConnectedPipesWithOneWatt.Add(view.Key, new Dictionary<string, Dictionary<string, List<Pipe>>>()); // добавляем вид
            //                    if (!groupConnectedPipesWithOneWatt[view.Key].ContainsKey(watt.Key)) groupConnectedPipesWithOneWatt[view.Key].Add(watt.Key, new Dictionary<string, List<Pipe>>()); // добавляем группу
            //                    if (!groupConnectedPipesWithOneWatt[view.Key][watt.Key].ContainsKey(group)) groupConnectedPipesWithOneWatt[view.Key][watt.Key].Add(group, new List<Pipe>()); // добавляем мощность и список труб
            //                    if (!groupConnectedPipesWithOneWatt[view.Key][watt.Key][group].Contains(main_pipe)) groupConnectedPipesWithOneWatt[view.Key][watt.Key][group].Add(main_pipe); // добавляем главную трубу
            //                    continue;
            //                }

            //                ConnectorSet pipe_con = con_pipe.ConnectorManager.Connectors; // получаем список Connectors для второй трубы 
            //                List<FamilyInstance> list_fit_con = new List<FamilyInstance>(); // список хранения фиттингов второй трубы

            //                foreach (Connector connector in pipe_con) // смотрим каждый connector
            //                {
            //                    foreach (Connector fitting in connector.AllRefs) // получаем каждый фиттинг, присоединенный к к трубе
            //                    {
            //                        if (fitting.Owner is FamilyInstance && list_fit.Contains(fitting.Owner.Id) /*&& param_main_pipe == param_coin_pipe*/ /*&& (typeelbow != 6 && typeelbow != 8 && typeelbow != 22 && typeelbow != 21)*/) // проверка, что фиттинг и есть фиттинг и коннектор второй трубы содержится в списке 
            //                        {
            //                            FamilyInstance fittingowner = fitting.Owner as FamilyInstance;
            //                            typeelbow = 0;
            //                            if (fittingowner?.Symbol?.Family is Family famfitting)
            //                            {
            //                                typeelbow = famfitting.get_Parameter(BuiltInParameter.FAMILY_CONTENT_PART_TYPE).AsInteger();
            //                            }

            //                            if (!groupConnectedPipesWithOneWatt.ContainsKey(view.Key)) groupConnectedPipesWithOneWatt.Add(view.Key, new Dictionary<string, Dictionary<string, List<Pipe>>>()); // добавляем 3d-вид
            //                            if (!groupConnectedPipesWithOneWatt[view.Key].ContainsKey(watt.Key)) groupConnectedPipesWithOneWatt[view.Key].Add(watt.Key, new Dictionary<string, List<Pipe>>()); // добавляем группу
            //                            if (!groupConnectedPipesWithOneWatt[view.Key][watt.Key].ContainsKey(group)) groupConnectedPipesWithOneWatt[view.Key][watt.Key].Add(group, new List<Pipe>()); // добавляем высоту и список труб
            //                            if (!groupConnectedPipesWithOneWatt[view.Key][watt.Key][group].Contains(main_pipe)) groupConnectedPipesWithOneWatt[view.Key][watt.Key][group].Add(main_pipe); // добавляем главную трубу

            //                            groupConnectedPipesWithOneWatt[view.Key][watt.Key][group].Add(con_pipe); // добавляем вторуб трубу главной трубы
            //                        }
            //                    }
            //                }

            //            }
            //            i++;
            //        }
            //    }
            //}
            #endregion
            groupPipesbyWattInViewport.Clear();
            /*string checking_1 = "";

            foreach (var view in groupConnectedPipesWithOneWatt)
            {
                checking_1 += doc.GetElement(view.Key.ViewId).Name + "\n";
                foreach (var watt in view.Value)
                {
                    checking_1 += "Мощность " + watt.Key + "\n";
                    foreach (var group in watt.Value)
                    {
                        checking_1 += group.Key + " ";
                        foreach (var pipe in group.Value)
                        {
                            checking_1 += pipe.Id + ", ";
                        }
                        checking_1 += "\n";
                    }
                    checking_1 += "\n";
                }
                checking_1 += "\n";
            }

            TaskDialog.Show("Проверка", checking_1);*/

            #endregion
            //TaskDialog.Show("Группировка трубопроводов по мощности и по соединенности", "Стоп Группировка трубопроводов по мощности и по соединенности");
            Dictionary<Viewport, Dictionary<string, Dictionary<string, List<Pipe>>>> new_groupConnectedPipesWithOneWatt = new Dictionary<Viewport, Dictionary<string, Dictionary<string, List<Pipe>>>>();
            #region c.3 Группировка последовательно расположенных труб по мощности на определенном виде, на определенном листе
            // Новая группировка (начать здесь!)
            // словарь хранения группы трубопроводов по одной высоте, которые присоединены
            //Dictionary<Viewport, Dictionary<double, Dictionary<string, List<Pipe>>>> new_groupConnectedPipesWithOneHeightInView3D = new Dictionary<Viewport, Dictionary<double, Dictionary<string, List<Pipe>>>>();
            //string my_group = "";
            foreach (var view in groupConnectedPipesWithOneWatt) // смотрим каждый вид
            {
                GC.Collect();      // Принудительный запуск GC
                GC.WaitForPendingFinalizers(); // Ждем завершения финализаторов
                GC.Collect();      // Повторно вызываем GC (иногда помогает)
                Thread.Sleep(50);  // Даем немного времени системе освободить память
                foreach (var watt in view.Value) // смотрим каждую высоту на определнном 3d виде
                {
                    int cor = 1;
                    int x = 1;
                    my_group = "Группа " + x + ":";
                    List<int> deactivate_iterator = new List<int>();// деактивированные итераторы
                    Dictionary<String, List<Pipe>> group_pipes = new Dictionary<String, List<Pipe>>(); // группа сохранения труб
                    Dictionary<int, string> iterator_group = new Dictionary<int, string>();


                    foreach (var group_i in watt.Value)
                    {
                        iterator_group.Add(cor, group_i.Key);
                        cor++;
                    }


                    foreach (var iter in iterator_group)
                    {
                        my_group = "Группа " + x + ":";
                        if (deactivate_iterator.Contains(iter.Key))
                        {
                            continue;
                        }

                        for (int i = 1; i <= iterator_group.Count; i++)
                        {

                            if (deactivate_iterator.Contains(i))
                            {
                                continue;
                            }

                            if (!new_groupConnectedPipesWithOneWatt.ContainsKey(view.Key)) new_groupConnectedPipesWithOneWatt.Add(view.Key, new Dictionary<string, Dictionary<string, List<Pipe>>>());
                            if (!new_groupConnectedPipesWithOneWatt[view.Key].ContainsKey(watt.Key)) new_groupConnectedPipesWithOneWatt[view.Key].Add(watt.Key, new Dictionary<string, List<Pipe>>());
                            if (!new_groupConnectedPipesWithOneWatt[view.Key][watt.Key].ContainsKey(my_group)) new_groupConnectedPipesWithOneWatt[view.Key][watt.Key].Add(my_group, new List<Pipe>());

                            if (new_groupConnectedPipesWithOneWatt[view.Key][watt.Key][my_group].Count == 0)
                            {
                                new_groupConnectedPipesWithOneWatt[view.Key][watt.Key][my_group].AddRange(groupConnectedPipesWithOneWatt[view.Key][watt.Key][iterator_group[i]]);
                                deactivate_iterator.Add(i);
                                i = 1;
                            }

                            else
                            {
                                foreach (var contain in groupConnectedPipesWithOneWatt[view.Key][watt.Key][iterator_group[i]])
                                {
                                    if (new_groupConnectedPipesWithOneWatt[view.Key][watt.Key][my_group].Contains(contain))
                                    {
                                        new_groupConnectedPipesWithOneWatt[view.Key][watt.Key][my_group] = new_groupConnectedPipesWithOneWatt[view.Key][watt.Key][my_group]
                                                                                .Union(groupConnectedPipesWithOneWatt[view.Key][watt.Key][iterator_group[i]])
                                                                                .ToList();

                                        deactivate_iterator.Add(i);

                                        i = 1;
                                        break;
                                    }
                                }
                            }

                        }
                        x++;
                    }
                }
            }

            groupConnectedPipesWithOneWatt.Clear();
            /*string checking_2 = "";

            foreach (var view in new_groupConnectedPipesWithOneWatt)
            {
                checking_2 += doc.GetElement(view.Key.ViewId).Name + "\n";
                foreach (var watt in view.Value)
                {
                    checking_2 += "Высота " + watt.Key + "\n";
                    foreach (var group in watt.Value)
                    {
                        checking_2 += group.Key + " ";
                        foreach (var pipe in group.Value)
                        {
                            checking_2 += pipe.Id + ", ";
                        }
                        checking_2 += "\n";
                    }
                    checking_2 += "\n";
                }
                checking_2 += "\n";
            }

            TaskDialog.Show("Проверка", checking_2);*/



            #endregion
            //TaskDialog.Show("Группировка последовательно расположенных труб по мощности на определенном виде, на определенном листе", "Стоп время Группировка последовательно расположенных труб по мощности на определенном виде, на определенном листе");

            #region c.4 Проверка Марок, что это и есть марка и внутри марки есть параметр ADSK_Тепловая_мощность

            List<Family> fams = new List<Family>(); // устарело

            Dictionary<Family, List<string>> new_fams = new Dictionary<Family, List<string>>();
            new_fams = GetTagsByWatt(doc);
            Dictionary<Family, List<ElementId>> famtags = new Dictionary<Family, List<ElementId>>();




            foreach (var fam in fams)
            {
                famtags.Add(fam, new List<ElementId>());
                foreach (var depend in fam.GetDependentElements(new ElementClassFilter(typeof(IndependentTag))))
                {
                    IndependentTag tag = doc.GetElement(depend) as IndependentTag;
                    var familysymbol = doc.GetElement(tag.GetTypeId());
                    foreach (Parameter param in familysymbol.Parameters)
                    {
                        InternalDefinition intdef = param.Definition as InternalDefinition;
                        if (intdef.Name == "Тепловая мощность" && param.AsValueString() == "Да")
                        {
                            famtags[fam].Add(tag.Id);
                        }
                    }
                }
            }


            // новый поиск
            foreach (var fam in new_fams)
            {
                famtags.Add(fam.Key, new List<ElementId>());
                foreach (var depend in fam.Key.GetDependentElements(new ElementClassFilter(typeof(IndependentTag))))
                {
                    IndependentTag tag = doc.GetElement(depend) as IndependentTag;
                    var familysymbol = doc.GetElement(tag.GetTypeId());
                    foreach (Parameter param in familysymbol.Parameters)
                    {
                        InternalDefinition intdef = param.Definition as InternalDefinition;
                        if (fam.Value.Contains(intdef.Name) && param.AsValueString() == "Да")
                        {
                            famtags[fam.Key].Add(tag.Id);
                        }
                    }
                }
            }
            // проверка
            /*string str1 = "";
            foreach (var fam in famtags)
            {
                str1 += doc.GetElement(fam.Key.Id).Name + "\n";
                foreach (var tag in fam.Value)
                {
                    str1 += tag + "\n";
                }
                str1 += "\n";
            }
            TaskDialog.Show("Марки труб", str1);*/
            #endregion
            //TaskDialog.Show("Марки", "Стоп время Проверка Марок, что это и есть марка и внутри марки есть параметр ADSK_Тепловая_мощность");
            Dictionary<Viewport, Dictionary<string, Dictionary<string, List<Pipe>>>> wrong_groupConnectedPipesWithOneWatt = new Dictionary<Viewport, Dictionary<string, Dictionary<string, List<Pipe>>>>();

            #region c.5 Фильтрация трубопроводов по отсутствию на них марок

            Dictionary<Viewport, List<ElementId>> ref_tagsInViewports = new Dictionary<Viewport, List<ElementId>>();
            foreach (var viewport in tagsInViewports)
            {
                ref_tagsInViewports.Add(viewport.Key, new List<ElementId>());
                foreach (var tag in viewport.Value)
                {
                    //TaskDialog.Show("ID", tag.Id.ToString());
                    if (tag is IndependentTag && famtags.Values.Any(list => list.Contains(tag.Id)))
                    {
                        //TaskDialog.Show("ID",tag.Id.ToString());
                        foreach (Reference ref_tag in tag.GetTaggedReferences())
                        {
                            ref_tagsInViewports[viewport.Key].Add(ref_tag.ElementId);
                        }
                    }
                }
            }

            //Parameter param_pipe = null;
            //string str_param_pipe = "";
            foreach (var view in new_groupConnectedPipesWithOneWatt)
            {
                foreach (var watt in view.Value)
                {
                    foreach (var group in watt.Value)
                    {
                        HashSet<Pipe> correct_Pipes = new HashSet<Pipe>();
                        bool flag = false;
                        foreach (var pipe in group.Value)
                        {
                            if (!ref_tagsInViewports[view.Key].Contains(pipe.Id))
                            {
                                continue;
                            }
                            else
                            {
                                if (doc.GetElement(pipe.Id).LookupParameter("ADSK_Тепловая мощность").HasValue)
                                {
                                    flag = true;
                                    break;
                                }
                                else { continue; }
                            }
                        }
                        if (flag)
                        {
                            continue;
                        }
                        else
                        {

                            if (!wrong_groupConnectedPipesWithOneWatt.ContainsKey(view.Key)) wrong_groupConnectedPipesWithOneWatt.Add(view.Key, new Dictionary<string, Dictionary<string, List<Pipe>>>());
                            if (!wrong_groupConnectedPipesWithOneWatt[view.Key].ContainsKey(watt.Key)) wrong_groupConnectedPipesWithOneWatt[view.Key].Add(watt.Key, new Dictionary<string, List<Pipe>>());
                            if (!wrong_groupConnectedPipesWithOneWatt[view.Key][watt.Key].ContainsKey(group.Key)) wrong_groupConnectedPipesWithOneWatt[view.Key][watt.Key].Add(group.Key, new List<Pipe>());
                            foreach (var pipe in group.Value)
                            {
                                //if (pipe.LookupParameter("ADSK_Тепловая мощность").AsValueString() != str_param_pipe)
                                wrong_groupConnectedPipesWithOneWatt[view.Key][watt.Key][group.Key].Add(pipe);
                            }
                        }
                    }
                }
            }
            /*string checking_3 = "";

            foreach (var view in wrong_groupConnectedPipesWithOneWatt)
            {
                checking_3 += doc.GetElement(view.Key.ViewId).Name + "\n";
                foreach (var watt in view.Value)
                {
                    checking_3 += watt.Key + "\n";
                    foreach (var group in watt.Value)
                    {
                        checking_3 += group.Key + " ";
                        foreach (var pipe in group.Value)
                        {
                            checking_3 += pipe.Id + ", ";
                        }
                        checking_3 += "\n";
                    }
                    checking_3 += "\n";
                }
                checking_3 += "\n";
            }

            TaskDialog.Show("Проверка_3_ошибки", checking_3);*/

            // новый поиск
            /* Parameter param_pipe = null;
             string str_param_pipe = "";
             foreach (var view in new_groupConnectedPipesWithOneWatt)
             {
                 foreach (var watt in view.Value)
                 { 
                     foreach (var group in watt.Value)
                     {
                         HashSet<Pipe> correct_pipes = new HashSet<Pipe>();
                         foreach (var pipe in group.Value)
                         {
                             if (ref_tagsInViewports[view.Key].Contains(pipe.Id)) // если марка указывает на трубу
                             {
                                 param_pipe = pipe.LookupParameter("ADSK_Тепловая мощность");
                                 str_param_pipe = param_pipe.AsValueString(); // получаем значение мощности трубы, к которой привязана марка

                                 foreach (var pipe_1 in group.Value)
                                 {
                                     Parameter param_pipe_1 = null;
                                     string str_param_pipe_1 = "";
                                     param_pipe_1 = pipe_1.LookupParameter("ADSK_Тепловая мощность");
                                     str_param_pipe_1 = param_pipe_1.AsValueString(); // получаем значение мощности трубы, к кторой привязана марка
                                     if (str_param_pipe_1 == str_param_pipe)
                                     {
                                         correct_pipes.Add(pipe_1);
                                         //TaskDialog.Show("LOL", $"Добавил \n {doc.GetElement(view.Key.ViewId).Name} \n {pipe_1.Id}");
                                     }
                                     else
                                     {
                                         continue;
                                     }
                                 }
                             }
                         }

                         if (!wrong_groupConnectedPipesWithOneWatt.ContainsKey(view.Key)) wrong_groupConnectedPipesWithOneWatt.Add(view.Key, new Dictionary<string, Dictionary<string, List<Pipe>>>());
                         if (!wrong_groupConnectedPipesWithOneWatt[view.Key].ContainsKey(watt.Key)) wrong_groupConnectedPipesWithOneWatt[view.Key].Add(watt.Key, new Dictionary<string, List<Pipe>>());
                         if (!wrong_groupConnectedPipesWithOneWatt[view.Key][watt.Key].ContainsKey(group.Key)) wrong_groupConnectedPipesWithOneWatt[view.Key][watt.Key].Add(group.Key, new List<Pipe>());
                         foreach (var pipe in group.Value)
                         {
                             if (!correct_pipes.Contains(pipe)) 
                             {
                                 wrong_groupConnectedPipesWithOneWatt[view.Key][watt.Key][group.Key].Add(pipe);
                             }
                         }
                     }
                 }
             }*/
            #endregion

            #endregion

            stopwatch.Stop(); // засечка времени
            TimeSpan elapsed = stopwatch.Elapsed; // получаем время
            string formattedTime = $"{elapsed.Minutes} мин {elapsed.Seconds} сек {elapsed.Milliseconds} мс"; // формат времени
            TaskDialog.Show("Время работы", formattedTime);


            #region Excel
            // Открываем диалог сохранения файла
            #region
            SaveFileDialog saveFileDialog = new SaveFileDialog
            {
                Title = "Сохранить Excel-файл",
                Filter = "Excel файлы (*.xlsx)|*.xlsx",
                FileName = "WrongPipes.xlsx", // Значение по умолчанию
                DefaultExt = "xlsx"
            };

            if (saveFileDialog.ShowDialog() != DialogResult.OK)
            {
                TaskDialog.Show("Отмена", "Сохранение отменено пользователем.");
                return 0; // Если пользователь отменил — выход
            }

            string filePath = saveFileDialog.FileName; // Путь к файлу
            #endregion


            ExcelPackage.LicenseContext = LicenseContext.NonCommercial;

            using (ExcelPackage package = new ExcelPackage())
            {
                // 🟢 Лист 1: "Трубы без отметки"
                #region
                ExcelWorksheet sheet1 = package.Workbook.Worksheets.Add("Трубы без отметки"); // создаем лист в Excel Трубы без отметки

                int row = 1; // Начальная строка
                ViewSheet nextsheet = null; // обнуляем лист

                foreach (var view3d in wrong_groupConnectedPipesWithOneHeightInView3D)
                {
                    if (nextsheet == null)
                    {
                        ViewSheet n_s = doc.GetElement(view3d.Key.SheetId) as ViewSheet;
                        sheet1.Cells[row, 1].Value = $"{n_s.Title.Substring(5).Trim()}"; // лист
                        sheet1.Cells[row, 1].Style.Font.Bold = true;
                        sheet1.Cells[row, 1].Style.Fill.PatternType = ExcelFillStyle.Solid; // Обязательный шаг
                        sheet1.Cells[row, 1].Style.Fill.BackgroundColor.SetColor(System.Drawing.Color.Yellow);

                        row++;
                        nextsheet = doc.GetElement(view3d.Key.SheetId) as ViewSheet;
                    }

                    else if (view3d.Key.SheetId.IntegerValue != nextsheet.Id.IntegerValue)
                    {
                        ViewSheet n_s = doc.GetElement(view3d.Key.SheetId) as ViewSheet;
                        sheet1.Cells[row, 1].Value = $"{n_s.Title.Substring(5).Trim()}"; // лист
                        sheet1.Cells[row, 1].Style.Font.Bold = true;
                        sheet1.Cells[row, 1].Style.Fill.PatternType = ExcelFillStyle.Solid; // Обязательный шаг
                        sheet1.Cells[row, 1].Style.Fill.BackgroundColor.SetColor(System.Drawing.Color.Yellow);
                        row++;
                        nextsheet = doc.GetElement(view3d.Key.SheetId) as ViewSheet;
                    }

                    sheet1.Cells[row, 1].Value = $"{doc.GetElement(view3d.Key.ViewId).Name}"; // вид
                    sheet1.Cells[row, 1].Style.Font.Bold = true;
                    sheet1.Cells[row, 1].Style.Fill.PatternType = ExcelFillStyle.Solid; // Обязательный шаг
                    sheet1.Cells[row, 1].Style.Fill.BackgroundColor.SetColor(System.Drawing.Color.Orange);
                    row++;
                    int i = 1;
                    foreach (var height in view3d.Value)
                    {

                        sheet1.Cells[row, 1].Value = "Группы: ";//"Высота " + height.Key;
                        sheet1.Cells[row, 1].Style.Font.Bold = true;

                        sheet1.Cells[row, 2].Value = "Список трубопроводов без высотных отметок ID";
                        sheet1.Cells[row, 2].Style.Font.Bold = true;

                        row++;
                        foreach (var group in height.Value)
                        {
                            sheet1.Cells[row, 1].Value = "Группа " + i + ":";
                            sheet1.Cells[row, 1].Style.Font.Bold = true;
                            i++;
                            int Col = 2;
                            foreach (var pipe in group.Value)
                            {
                                sheet1.Cells[row, Col].Value = pipe.Id + ";";
                                Col++;
                            }

                            row++;
                        }
                    }
                }
                sheet1.Column(1).AutoFit();
                wrong_groupConnectedPipesWithOneHeightInView3D.Clear(); // Очищение 
                #endregion
                // Лист "Трубы без размеров"
                #region
                ExcelWorksheet sheet2 = package.Workbook.Worksheets.Add("Трубы без размеров");
                nextsheet = null;
                row = 1; // Начальная строка

                // объединение двух словарей
                var InvalidGroups = invalidGroups.Concat(pipes_without_dimensions)
                                .GroupBy(kv => kv.Key)
                                .ToDictionary(
                                    g => g.Key,
                                    g => g.SelectMany(kv => kv.Value)
                                        .GroupBy(inner => inner.Key)
                                        .ToDictionary(
                                            innerGroup => innerGroup.Key,
                                            innerGroup => innerGroup.SelectMany(innerKv => innerKv.Value).ToList()
                                                )
                                                );
                invalidGroups.Clear();
                pipes_without_dimensions.Clear();
                // запись данных в Excel
                foreach (var viewport in InvalidGroups)
                {
                    if (nextsheet == null)
                    {
                        ViewSheet n_s = doc.GetElement(viewport.Key.SheetId) as ViewSheet;
                        sheet2.Cells[row, 1].Value = $"{n_s.Title.Substring(5).Trim()}"; // лист
                        sheet2.Cells[row, 1].Style.Font.Bold = true;
                        sheet2.Cells[row, 1].Style.Fill.PatternType = ExcelFillStyle.Solid; // Обязательный шаг
                        sheet2.Cells[row, 1].Style.Fill.BackgroundColor.SetColor(System.Drawing.Color.Yellow);

                        row++;
                        nextsheet = doc.GetElement(viewport.Key.SheetId) as ViewSheet;
                    }

                    else if (viewport.Key.SheetId.IntegerValue != nextsheet.Id.IntegerValue)
                    {
                        row++;
                        ViewSheet n_s = doc.GetElement(viewport.Key.SheetId) as ViewSheet;
                        sheet2.Cells[row, 1].Value = $"{n_s.Title.Substring(5).Trim()}"; // лист
                        sheet2.Cells[row, 1].Style.Font.Bold = true;
                        sheet2.Cells[row, 1].Style.Fill.PatternType = ExcelFillStyle.Solid; // Обязательный шаг
                        sheet2.Cells[row, 1].Style.Fill.BackgroundColor.SetColor(System.Drawing.Color.Yellow);
                        row++;
                        nextsheet = doc.GetElement(viewport.Key.SheetId) as ViewSheet;
                    }
                    sheet2.Cells[row, 1].Value = $"{doc.GetElement(viewport.Key.ViewId).Name}";
                    sheet2.Cells[row, 1].Style.Font.Bold = true;
                    sheet2.Cells[row, 1].Style.Fill.PatternType = ExcelFillStyle.Solid; // Обязательный шаг
                    sheet2.Cells[row, 1].Style.Fill.BackgroundColor.SetColor(System.Drawing.Color.Orange);
                    row++;

                    int i = 1;

                    sheet2.Cells[row, 1].Value = "Группы: ";
                    sheet2.Cells[row, 1].Style.Font.Bold = true;

                    sheet2.Cells[row, 2].Value = "Список ID трубопроводов без размеров";
                    sheet2.Cells[row, 2].Style.Font.Bold = true;


                    row++;
                    foreach (var group in viewport.Value)
                    {
                        sheet2.Cells[row, 1].Value = "Группа " + i + ":";
                        sheet2.Cells[row, 1].Style.Font.Bold = true;
                        i++;
                        int Col = 2;
                        foreach (var pipeID in group.Value)
                        {
                            sheet2.Cells[row, Col].Value = pipeID + ";";
                            Col++;
                        }
                        row++;

                    }
                }
                sheet2.Column(1).AutoFit();
                InvalidGroups.Clear();
                #endregion

                //// Лист "Трубы без марок"
                #region
                ExcelWorksheet sheet3 = package.Workbook.Worksheets.Add("Трубы без марок");
                nextsheet = null;
                row = 1; // Начальная строка

                foreach (var view in wrong_groupConnectedPipesWithOneWatt)
                {
                    if (nextsheet == null)
                    {
                        ViewSheet n_s = doc.GetElement(view.Key.SheetId) as ViewSheet;
                        sheet3.Cells[row, 1].Value = $"{n_s.Title.Substring(5).Trim()}"; // лист
                        sheet3.Cells[row, 1].Style.Font.Bold = true;
                        sheet3.Cells[row, 1].Style.Fill.PatternType = ExcelFillStyle.Solid; // Обязательный шаг
                        sheet3.Cells[row, 1].Style.Fill.BackgroundColor.SetColor(System.Drawing.Color.Yellow);

                        row++;
                        nextsheet = doc.GetElement(view.Key.SheetId) as ViewSheet;
                    }

                    else if (view.Key.SheetId.IntegerValue != nextsheet.Id.IntegerValue)
                    {
                        ViewSheet n_s = doc.GetElement(view.Key.SheetId) as ViewSheet;
                        sheet3.Cells[row, 1].Value = $"{n_s.Title.Substring(5).Trim()}"; // лист
                        sheet3.Cells[row, 1].Style.Font.Bold = true;
                        sheet3.Cells[row, 1].Style.Fill.PatternType = ExcelFillStyle.Solid; // Обязательный шаг
                        sheet3.Cells[row, 1].Style.Fill.BackgroundColor.SetColor(System.Drawing.Color.Yellow);
                        row++;
                        nextsheet = doc.GetElement(view.Key.SheetId) as ViewSheet;
                    }

                    sheet3.Cells[row, 1].Value = $"{doc.GetElement(view.Key.ViewId).Name}"; // вид
                    sheet3.Cells[row, 1].Style.Font.Bold = true;
                    sheet3.Cells[row, 1].Style.Fill.PatternType = ExcelFillStyle.Solid; // Обязательный шаг
                    sheet3.Cells[row, 1].Style.Fill.BackgroundColor.SetColor(System.Drawing.Color.Orange);
                    row++;
                    int i = 1;
                    foreach (var watt in view.Value)
                    {
                        sheet3.Cells[row, 1].Value = "Группы: ";//watt.Key + " ";
                        sheet3.Cells[row, 1].Style.Font.Bold = true;

                        sheet3.Cells[row, 2].Value = "Список трубопроводов без марок ID";
                        sheet3.Cells[row, 2].Style.Font.Bold = true;

                        row++;
                        foreach (var group in watt.Value)
                        {
                            sheet3.Cells[row, 1].Value = "Группа " + i + ":";
                            sheet3.Cells[row, 1].Style.Font.Bold = true;
                            i++;
                            int Col = 2;
                            foreach (var pipe in group.Value)
                            {
                                sheet3.Cells[row, Col].Value = pipe.Id + ";";
                                Col++;
                            }
                            row++;

                        }
                    }
                }
                sheet3.Column(1).AutoFit();
                #endregion
                // 🔵 Сохранение файла
                package.SaveAs(new FileInfo(filePath));
            }


            TaskDialog.Show("Экспорт", $"Файл сохранён:\n{filePath}");
            #endregion
            return Result.Succeeded; // результат успешен

            // для сохранения в словарь присоедиенных к главной трубе соседних труб по высоте
            void AddPipeToDictionaryHeight(Viewport view, string height, string group, Pipe pipe)
            {
                if (!groupConnectedPipesWithOneHeightInView3D.ContainsKey(view))
                    groupConnectedPipesWithOneHeightInView3D[view] = new Dictionary<string, Dictionary<string, List<Pipe>>>();

                if (!groupConnectedPipesWithOneHeightInView3D[view].ContainsKey(height))
                    groupConnectedPipesWithOneHeightInView3D[view][height] = new Dictionary<string, List<Pipe>>();

                if (!groupConnectedPipesWithOneHeightInView3D[view][height].ContainsKey(group))
                    groupConnectedPipesWithOneHeightInView3D[view][height][group] = new List<Pipe>();

                if (!groupConnectedPipesWithOneHeightInView3D[view][height][group].Contains(pipe))
                    groupConnectedPipesWithOneHeightInView3D[view][height][group].Add(pipe);
            }

            // для сохранения в словарь присоедиенных к главной трубе соседних труб по параллельности
            void AddPipeToDictionaryParallels(Viewport view, string groupXY, string group, Pipe pipe)
            {
                if (!groupConnectedParallelPipesInViewplan.ContainsKey(view))
                    groupConnectedParallelPipesInViewplan[view] = new Dictionary<string, Dictionary<string, List<Pipe>>>();

                if (!groupConnectedParallelPipesInViewplan[view].ContainsKey(groupXY))
                    groupConnectedParallelPipesInViewplan[view][groupXY] = new Dictionary<string, List<Pipe>>();

                if (!groupConnectedParallelPipesInViewplan[view][groupXY].ContainsKey(group))
                    groupConnectedParallelPipesInViewplan[view][groupXY][group] = new List<Pipe>();

                if (!groupConnectedParallelPipesInViewplan[view][groupXY][group].Contains(pipe))
                    groupConnectedParallelPipesInViewplan[view][groupXY][group].Add(pipe);
            }

            void AddPipeToDictionaryWatt(Viewport view, string watt, string group, Pipe pipe)
            {
                if (!groupConnectedPipesWithOneWatt.ContainsKey(view))
                    groupConnectedPipesWithOneWatt[view] = new Dictionary<string, Dictionary<string, List<Pipe>>>();

                if (!groupConnectedPipesWithOneWatt[view].ContainsKey(watt))
                    groupConnectedPipesWithOneWatt[view][watt] = new Dictionary<string, List<Pipe>>();

                if (!groupConnectedPipesWithOneWatt[view][watt].ContainsKey(group))
                    groupConnectedPipesWithOneWatt[view][watt][group] = new List<Pipe>();

                if (!groupConnectedPipesWithOneWatt[view][watt][group].Contains(pipe))
                    groupConnectedPipesWithOneWatt[view][watt][group].Add(pipe);
            }
        }

        #region Общие функции для высотных отметок, размеров и марок (Сделать, когда все будет согласовано)

        #endregion


        #region функции для марок
        // группировка всех трубопроводов по мощности
        private static Dictionary<string, List<Pipe>> GetGroupPipesbyWattInViewport(List<Pipe> pipes)
        {
            string group = "";
            Dictionary<string, List<Pipe>> grouppipes = new Dictionary<string, List<Pipe>>();
            foreach (var pipe in pipes)
            {
                foreach (Parameter param in pipe.Parameters)
                {
                    if (param.Definition.Name == "ADSK_Тепловая мощность")
                    {
                        group = param.AsValueString();
                        if (!grouppipes.ContainsKey(group))
                        {
                            grouppipes.Add(group, new List<Pipe>());
                            grouppipes[group].Add(pipe);
                        }
                        else
                        {
                            grouppipes[group].Add(pipe);
                        }
                    }
                }
            }

            return grouppipes;
        }
        // группировка всех трубопроводов
        private static Dictionary<string, List<Pipe>> GetGroupPipesInViewport(List<Pipe> pipes)
        {
            string group = "Группа";
            Dictionary<string, List<Pipe>> grouppipes = new Dictionary<string, List<Pipe>>();
            foreach (var pipe in pipes)
            {
                if (!grouppipes.ContainsKey(group))
                {
                    grouppipes.Add(group, new List<Pipe>());
                    grouppipes[group].Add(pipe);
                }
                else
                {
                    grouppipes[group].Add(pipe);
                }
            }

            return grouppipes;
        }
        // проверка, что у IndependentTag есть параметр ADSK_Тепловая_мощность
        private static Dictionary<Family, List<string>> GetTagsByWatt(Document doc)
        {
            var families = new FilteredElementCollector(doc).OfClass(typeof(Family)).Cast<Family>().ToList();


            List<Family> stack_fams = new List<Family>();
            foreach (var family in families)
            {
                if (family.FamilyCategory.Name == "Марки труб")
                {
                    //TaskDialog.Show("Name",family.Name);
                    stack_fams.Add(family);
                }
            }

            // получаем у семейства марки трубы типоразмеры
            Dictionary<Family, HashSet<ElementId>> SymbolsOfFamily = new Dictionary<Family, HashSet<ElementId>>();
            foreach (var family in stack_fams) // смотрим каждое семейство марки трубы
            {
                // находим все типоразмеры
                HashSet<ElementId> SymbolID = (HashSet<ElementId>)family.GetFamilySymbolIds();
                SymbolsOfFamily.Add(family, SymbolID);
            }
            /*foreach (var family in SymbolsOfFamily)
            {
                foreach(var symbol in family.Value)
                {
                    TaskDialog.Show("LOL",family.Key.Name + " " + doc.GetElement(symbol).ToString());
                }
                //TaskDialog.Show("LOL",family.Key.Name + " " + f);
            }*/

            Dictionary<Family, List<string>> list_families = new Dictionary<Family, List<string>>();


            foreach (var family in stack_fams)
            {
                list_families.Add(family, new List<string>());
                Document familyDocument = null;
                try
                {
                    familyDocument = doc.EditFamily(family);

                    /*var collector = new FilteredElementCollector(familyDocument).OfClass(typeof(Category));
                    string lol = "";
                    foreach (var col in collector)
                    {

                        lol += col.Name + " " + "\n";
                    }
                    TaskDialog.Show("LOL", lol);*/


                    bool flag = false;
                    FamilyManager famman = familyDocument.FamilyManager; // familymanager
                    FamilyParameterSet famparamset = famman.Parameters; // famparamset
                    foreach (FamilyParameter fam_param in famparamset) // смотри каждый параметр данного семейства
                    {
                        ParameterSet param_set = fam_param.AssociatedParameters; // получаем параметры, которые ассоциируются с param_set
                        foreach (Parameter param in param_set) // смотри каждый параметр в param_set
                        {
                            Element element = param.Element; // получаем элемент данного параметра
                            if (element is TextElement textelem) // если element является меткой
                            {
                                if (textelem.Text.Contains("ADSK_Тепловая мощность")) // Если внутри поля Text содержится ADSK_Тепловая_мощность
                                {
                                    flag = true;
                                    //TaskDialog.Show("LOL", fam_param.Definition.Name + ": " + textelem.Text);
                                    list_families[family].Add(fam_param.Definition.Name);
                                }
                            }
                        }
                    }
                    if (!flag) // если не нашел ассоциативные параметры то ищем сами метки
                    {
                        var textelements = new FilteredElementCollector(familyDocument).OfClass(typeof(TextElement)).Cast<TextElement>().ToList();
                        foreach (TextElement textelement in textelements)
                        {

                            if (textelement.Text.Contains("ADSK_Тепловая мощность"))
                            {
                                list_families[family].Add("");
                            }
                        }
                    }
                }
                catch
                {
                    // Пропускаем нередактируемые семейства
                }
                finally
                {
                    familyDocument?.Close(false);
                }
            }

            return list_families;
        }

        // Рекурсия
        #endregion

        #region Функции для высотных отметок
        static bool IsCheckHeightFormat(string text)
        {
            // Регулярное выражение, учитывающее пробелы после чисел
            Regex regex = new Regex(@"(\d+[,\.]\d{3})\s*([^\d\n]*)$");

            Match match = regex.Match(text);
            if (match.Success)
            {
                string heightValue = match.Groups[1].Value;
                string afterValue = match.Groups[2].Value.Trim();

                // Если после высоты (с учетом пробелов) есть символы, считаем некорректным
                if (!string.IsNullOrEmpty(afterValue))
                {
                    return false; //$"Некорректное значение высоты: {heightValue}";
                }
                return true; //$"Корректное значение высоты: {heightValue}";
            }

            return false; //"Высота не найдена";
        }

        private bool ArePipeEndsCloseEnough(Pipe pipe1, Pipe pipe2)
        {
            const double tolerance = 20.0 / 304.8; // Преобразование 20 мм в футы (Revit работает в футах)

            List<XYZ> pipe1Ends = GetPipeEndPoints(pipe1);
            List<XYZ> pipe2Ends = GetPipeEndPoints(pipe2);

            foreach (var end1 in pipe1Ends)
            {
                foreach (var end2 in pipe2Ends)
                {
                    if (end1.DistanceTo(end2) <= tolerance)
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        // Функция получения концов трубы
        private List<XYZ> GetPipeEndPoints(Pipe pipe)
        {
            List<XYZ> endpoints = new List<XYZ>();
            foreach (Connector connector in pipe.ConnectorManager.Connectors)
            {
                if (connector.ConnectorType == ConnectorType.End)
                {
                    endpoints.Add(connector.Origin);
                }
            }
            return endpoints;
        }

        private static bool IsGroupByCosOneandDistance(Pipe pipe1, Pipe pipe2, double distance)
        {

            LocationCurve loccurve_1 = pipe1.Location as LocationCurve;
            Curve curve_1 = loccurve_1.Curve;
            Line line_1 = curve_1 as Line;

            LocationCurve loccurve_2 = pipe2.Location as LocationCurve;
            Curve curve_2 = loccurve_2.Curve;
            Line line_2 = curve_2 as Line;

            double dot = line_1.Direction.DotProduct(line_2.Direction); // скалярное произведение векторов
            double cos = dot / (line_1.Direction.GetLength() * line_2.Direction.GetLength()); // итог
            bool Cosisone = Math.Abs(Math.Abs(cos) - 1) < 1e-6; //abs(abs(cos_theta) - 1) < tol
            if (Cosisone)
            {
                /*
                //// расстояние от первой линии до второй
                //XYZ pointOnFirst = (line_1.GetEndPoint(0) + line_1.GetEndPoint(1)); // точка на первой линии
                //XYZ projectOnSecond = line_2.Project(pointOnFirst).XYZPoint; // точка на второй линии

                //// расстояние от второй линии до первой
                //XYZ pointOnFirst_1 = (line_2.GetEndPoint(0) + line_2.GetEndPoint(1))/2; // точка на второй линии
                ////line_1.MakeUnbound();
                //XYZ projectOnSecond_1 = line_1.Project(pointOnFirst_1).XYZPoint; // точка на первой линии

                //double distance_1 = (pointOnFirst.DistanceTo(projectOnSecond) * 304.8);
                //double distance_2 = (pointOnFirst_1.DistanceTo(projectOnSecond_1) * 304.8);

                //if ((distance_1 <= distance || distance_2 <= distance) && (isOnSegment1 || isOnSegment2)
                //{

                //    return true;

                //}
                //return false;
                */
                Line infiniteline_2 = Line.CreateUnbound(line_2.Origin, line_2.Direction);

                int N = 10;
                for (int i = 0; i <= N; i++)
                {
                    double t = (double)i / N;
                    XYZ point = line_1.Evaluate(t, true);
                    IntersectionResult projection = infiniteline_2.Project(point);

                    if (projection != null)
                    {
                        XYZ projectedPoint = projection.XYZPoint;

                        // получаем начало и конец line_2
                        XYZ start = line_2.GetEndPoint(0);
                        XYZ end = line_2.GetEndPoint(1);

                        // проверяем, лежит ли точка внтури отрезка line2
                        bool isOnSegment =
                        projectedPoint.X >= Math.Min(start.X, end.X) && projectedPoint.X <= Math.Max(start.X, end.X) &&
                        projectedPoint.Y >= Math.Min(start.Y, end.Y) && projectedPoint.Y <= Math.Max(start.Y, end.Y) &&
                        projectedPoint.Z >= Math.Min(start.Z, end.Z) && projectedPoint.Z <= Math.Max(start.Z, end.Z);

                        // вычисляем, если точка на отрезке
                        double? distance_1 = null;
                        if (isOnSegment) // точка есть на второй бесконечной линии, параллельной первой
                        {
                            distance_1 = (point.DistanceTo(projectedPoint) * 304.8);
                            if (distance_1 <= distance) // если distance_1 <= 300
                            {
                                return true;
                            }
                            else
                            {
                                return false; // 
                            }
                        }
                        else
                        {
                            continue;
                        }
                    }
                }
                return false; // если не нашел никаких точек соприкосновения
            }
            else
            {
                return false;
            }
        }
        #endregion

    }


}
