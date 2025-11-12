using Autodesk.Revit.UI;
using Newtonsoft.Json.Linq;
using revit_mcp_sdk.API.Base;
using System;

namespace SampleCommandSet.Commands.Query
{
    /// <summary>
    /// Find elements by filters.
    /// JSON-RPC method: find_elements
    /// params: {
    ///   categoryList?: string[],                 // BuiltInCategory names
    ///   classList?: string[],                    // e.g. "Wall", "FamilyInstance"
    ///   viewId?: long,                           // restrict to a view
    ///   onlyVisible?: bool,                      // default true
    ///   limit?: int,                             // default 200
    ///   paramFilters?: [ { name, op, value } ]   // op: equals|contains|gt|lt
    /// }
    /// returns: [{ id, uniqueId, name, category }]
    /// </summary>
    public class FindElementsCommand : ExternalEventCommandBase
    {
        private FindElementsEventHandler _handler => (FindElementsEventHandler)Handler;

        public override string CommandName => "find_elements";

        public FindElementsCommand(UIApplication uiApp)
            : base(new FindElementsEventHandler(), uiApp)
        {
        }

        public override object Execute(JObject parameters, string requestId)
        {
            _handler.CategoryList = parameters?["categoryList"]?.ToObject<string[]>();
            _handler.ClassList = parameters?["classList"]?.ToObject<string[]>();
            _handler.ViewId = parameters?["viewId"]?.Value<long?>();
            _handler.OnlyVisible = parameters?["onlyVisible"]?.Value<bool?>() ?? true;
            _handler.Limit = parameters?["limit"]?.Value<int?>() ?? 200;
            _handler.ParamFilters = parameters?["paramFilters"]?.ToObject<FindElementsEventHandler.ParamFilter[]>();

            if (!RaiseAndWaitForCompletion(30000))
                throw new TimeoutException("find_elements timeout");

            return _handler.Result;
        }
    }
}
