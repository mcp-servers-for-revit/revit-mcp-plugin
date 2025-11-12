using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using revit_mcp_sdk.API.Interfaces;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace SampleCommandSet.Commands.Access
{
    public class GetParametersEventHandler : IExternalEventHandler, IWaitableExternalEventHandler
    {
        public List<string> ElementIds { get; set; }
        public List<string> ParamNames { get; set; }

        public object Result { get; private set; }

        private readonly ManualResetEvent _resetEvent = new ManualResetEvent(false);

        public bool WaitForCompletion(int timeoutMilliseconds = 15000)
        {
            return _resetEvent.WaitOne(timeoutMilliseconds);
        }

        public void Execute(UIApplication app)
        {
            try
            {
                var doc = app.ActiveUIDocument.Document;
                var results = new List<object>();

                foreach (var idStr in ElementIds ?? Enumerable.Empty<string>())
                {
                    if (!int.TryParse(idStr, out int idVal))
                        continue;

                    var element = doc.GetElement(new ElementId(idVal));
                    if (element == null)
                        continue;

                    var paramEntries = new List<object>();

                    if (ParamNames != null && ParamNames.Any())
                    {
                        foreach (var name in ParamNames)
                        {
                            var p = element.LookupParameter(name);
                            if (p != null)
                                paramEntries.Add(MakeParamEntry(p));
                        }
                    }
                    else
                    {
                        foreach (Parameter p in element.Parameters)
                        {
                            if (p?.Definition == null) continue;
                            paramEntries.Add(MakeParamEntry(p));
                        }
                    }

                    results.Add(new
                    {
                        elementId = idStr,
                        parameters = paramEntries
                    });
                }

                Result = results;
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

        private object MakeParamEntry(Parameter p)
        {
            string name = p.Definition?.Name ?? "";
            string storageType = p.StorageType.ToString();
            bool isReadOnly = p.IsReadOnly;
            bool hasValue = p.HasValue;

            object value = null;
            try
            {
                switch (p.StorageType)
                {
                    case StorageType.String:
                        value = p.AsString();
                        break;
                    case StorageType.Double:
                        value = p.AsDouble();
                        break;
                    case StorageType.Integer:
                        value = p.AsInteger();
                        break;
                    case StorageType.ElementId:
                        value = p.AsElementId()?.IntegerValue;
                        break;
                    default:
                        value = null;
                        break;
                }
            }
            catch { }

            return new
            {
                name,
                value,
                storageType,
                isReadOnly,
                hasValue
            };
        }

        public string GetName()
        {
            return "get parameters";
        }
    }
}

