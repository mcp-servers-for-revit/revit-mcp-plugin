using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using revit_mcp_sdk.API.Interfaces;
using SampleCommandSet.Extensions;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace SampleCommandSet.Commands.Query
{
    public class FindElementsEventHandler : IExternalEventHandler, IWaitableExternalEventHandler
    {
        public class ParamFilter
        {
            public string Name { get; set; }
            public string Op { get; set; } // equals|contains|gt|lt
            public string Value { get; set; }
        }

        public string[] CategoryList { get; set; }
        public string[] ClassList { get; set; }
        public long? ViewId { get; set; }
        public bool OnlyVisible { get; set; } = true;
        public int? Limit { get; set; } = 200;
        public ParamFilter[] ParamFilters { get; set; }

        public object Result { get; private set; }

        private readonly ManualResetEvent _resetEvent = new ManualResetEvent(false);

        public bool WaitForCompletion(int timeoutMilliseconds = 25000)
        {
            return _resetEvent.WaitOne(timeoutMilliseconds);
        }

        public void Execute(UIApplication app)
        {
            try
            {
                var doc = app.ActiveUIDocument.Document;

                FilteredElementCollector collector;
                if (ViewId.HasValue)
                {
                    collector = new FilteredElementCollector(doc, new ElementId((int)ViewId.Value));
                }
                else
                {
                    collector = new FilteredElementCollector(doc);
                }

                collector = collector.WhereElementIsNotElementType();

                // Category filter
                if (CategoryList != null && CategoryList.Length > 0)
                {
                    var validCats = new List<BuiltInCategory>();
                    foreach (var c in CategoryList)
                    {
                        if (Enum.TryParse(c, out BuiltInCategory bic))
                            validCats.Add(bic);
                    }
                    if (validCats.Count > 0)
                        collector = collector.WherePasses(new ElementMulticategoryFilter(validCats));
                }

                // Class-name based filter
                IEnumerable<Element> elems = collector.ToElements();
                if (ClassList != null && ClassList.Length > 0)
                {
                    var set = new HashSet<string>(ClassList);
                    elems = elems.Where(e => set.Contains(e.GetType().Name));
                }

                // Visibility filter
                if (OnlyVisible && ViewId.HasValue)
                {
                    var view = doc.GetElement(new ElementId((int)ViewId.Value)) as View;
                    if (view != null)
                        elems = elems.Where(e => !e.IsHidden(view));
                }

                // Parameter filters
                if (ParamFilters != null && ParamFilters.Length > 0)
                {
                    elems = elems.Where(e => MatchParamFilters(e, ParamFilters));
                }

                // Limit
                int limit = Math.Max(1, Limit ?? 200);
                elems = elems.Take(limit);

                var result = elems.Select(e => new
                {
                    id = e.Id.GetIdValue(),
                    uniqueId = e.UniqueId,
                    name = e.Name,
                    category = e.Category?.Name
                }).ToList();

                Result = result;
            }
            catch (Exception ex)
            {
                Result = new { error = ex.Message };
            }
            finally
            {
                _resetEvent.Set();
            }
        }

        private bool MatchParamFilters(Element e, ParamFilter[] filters)
        {
            foreach (var f in filters)
            {
                var p = e.LookupParameter(f.Name);
                if (p == null) return false;

                var op = (f.Op ?? "equals").ToLowerInvariant();
                var target = f.Value ?? string.Empty;

                switch (p.StorageType)
                {
                    case StorageType.String:
                        var sv = p.AsString() ?? string.Empty;
                        if (op == "equals" && !string.Equals(sv, target, StringComparison.OrdinalIgnoreCase)) return false;
                        if (op == "contains" && sv.IndexOf(target, StringComparison.OrdinalIgnoreCase) < 0) return false;
                        if (op != "equals" && op != "contains") return false;
                        break;
                    case StorageType.Integer:
                        if (!int.TryParse(target, out int iv)) return false;
                        var pi = p.AsInteger();
                        if (op == "equals" && pi != iv) return false;
                        if (op == "gt" && !(pi > iv)) return false;
                        if (op == "lt" && !(pi < iv)) return false;
                        if (op != "equals" && op != "gt" && op != "lt") return false;
                        break;
                    case StorageType.Double:
                        if (!double.TryParse(target, out double dv)) return false;
                        var pd = p.AsDouble();
                        const double tol = 1e-9;
                        if (op == "equals" && Math.Abs(pd - dv) > tol) return false;
                        if (op == "gt" && !(pd > dv)) return false;
                        if (op == "lt" && !(pd < dv)) return false;
                        if (op != "equals" && op != "gt" && op != "lt") return false;
                        break;
                    case StorageType.ElementId:
                        // Simplified: ignore ElementId checks in filters
                        return false;
                    default:
                        return false;
                }
            }
            return true;
        }

        public string GetName()
        {
            return "find elements";
        }
    }
}
