using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Newtonsoft.Json.Linq;
using revit_mcp_sdk.API.Interfaces;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace SampleCommandSet.Commands.Modify
{
    public class SetParametersEventHandler : IExternalEventHandler, IWaitableExternalEventHandler
    {
        public class ParamAssignment
        {
            public string Name { get; set; }
            public JToken Value { get; set; }
        }

        public class ElementUpdate
        {
            public string ElementId { get; set; }
            public List<ParamAssignment> Parameters { get; set; } = new List<ParamAssignment>();
        }

        public class ElementResult
        {
            public string ElementId { get; set; }
            public int UpdatedCount { get; set; }
            public List<string> Errors { get; set; } = new List<string>();
        }

        public List<ElementUpdate> Updates { get; set; }
        public bool DryRun { get; set; }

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
                var elementResults = new List<ElementResult>();

                using (var tx = new Transaction(doc, DryRun ? "[DryRun] Set Parameters" : "Set Parameters"))
                {
                    if (!DryRun)
                        tx.Start();

                    foreach (var upd in Updates ?? Enumerable.Empty<ElementUpdate>())
                    {
                        var er = new ElementResult { ElementId = upd.ElementId };

                        if (!int.TryParse(upd.ElementId, out int idVal))
                        {
                            er.Errors.Add($"Invalid ElementId: {upd.ElementId}");
                            elementResults.Add(er);
                            continue;
                        }

                        var element = doc.GetElement(new ElementId(idVal));
                        if (element == null)
                        {
                            er.Errors.Add($"Element not found: {upd.ElementId}");
                            elementResults.Add(er);
                            continue;
                        }

                        foreach (var pa in upd.Parameters ?? Enumerable.Empty<ParamAssignment>())
                        {
                            try
                            {
                                var p = element.LookupParameter(pa.Name);
                                if (p == null)
                                {
                                    er.Errors.Add($"Parameter not found: {pa.Name}");
                                    continue;
                                }
                                if (p.IsReadOnly)
                                {
                                    er.Errors.Add($"Parameter read-only: {pa.Name}");
                                    continue;
                                }

                                if (DryRun)
                                {
                                    // Validate assignability without writing
                                    if (!CanAssign(p, pa.Value, out var reason))
                                        er.Errors.Add($"{pa.Name} not assignable: {reason}");
                                    else
                                        er.UpdatedCount++;
                                }
                                else
                                {
                                    if (!Assign(p, pa.Value, out var reason))
                                        er.Errors.Add($"Failed {pa.Name}: {reason}");
                                    else
                                        er.UpdatedCount++;
                                }
                            }
                            catch (Exception ex)
                            {
                                er.Errors.Add($"{pa.Name}: {ex.Message}");
                            }
                        }

                        elementResults.Add(er);
                    }

                    if (!DryRun)
                        tx.Commit();
                }

                int total = elementResults.Count;
                int updated = elementResults.Sum(x => x.UpdatedCount);
                int errors = elementResults.Sum(x => x.Errors.Count);

                Result = new
                {
                    summary = new { elements = total, assignments = updated, errors },
                    results = elementResults
                };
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

        private bool CanAssign(Parameter p, JToken value, out string reason)
        {
            try
            {
                switch (p.StorageType)
                {
                    case StorageType.String:
                        reason = null; return true;
                    case StorageType.Double:
                        if (value == null) { reason = "null"; return false; }
                        if (value.Type == JTokenType.Float || value.Type == JTokenType.Integer) { reason = null; return true; }
                        if (double.TryParse(value.ToString(), out _)) { reason = null; return true; }
                        reason = "expect number"; return false;
                    case StorageType.Integer:
                        if (value == null) { reason = "null"; return false; }
                        if (value.Type == JTokenType.Integer || value.Type == JTokenType.Boolean) { reason = null; return true; }
                        if (int.TryParse(value.ToString(), out _)) { reason = null; return true; }
                        reason = "expect integer"; return false;
                    case StorageType.ElementId:
                        // Simplified: ElementId assignment is not supported yet
                        reason = "ElementId not supported"; return false;
                    default:
                        reason = "Unsupported storage type"; return false;
                }
            }
            catch (Exception ex)
            {
                reason = ex.Message;
                return false;
            }
        }

        private bool Assign(Parameter p, JToken value, out string reason)
        {
            reason = null;
            switch (p.StorageType)
            {
                case StorageType.String:
                    return p.Set(value?.ToString() ?? string.Empty);
                case StorageType.Double:
                    if (value == null) { reason = "null"; return false; }
                    double d;
                    if (value.Type == JTokenType.Float || value.Type == JTokenType.Integer) d = value.Value<double>();
                    else if (!double.TryParse(value.ToString(), out d)) { reason = "parse double"; return false; }
                    return p.Set(d);
                case StorageType.Integer:
                    if (value == null) { reason = "null"; return false; }
                    int i;
                    if (value.Type == JTokenType.Boolean) i = value.Value<bool>() ? 1 : 0;
                    else if (value.Type == JTokenType.Integer) i = value.Value<int>();
                    else if (!int.TryParse(value.ToString(), out i)) { reason = "parse int"; return false; }
                    return p.Set(i);
                case StorageType.ElementId:
                    reason = "ElementId not supported"; return false;
                default:
                    reason = "Unsupported storage type"; return false;
            }
        }

        public string GetName()
        {
            return "set parameters";
        }
    }
}
