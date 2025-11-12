using Autodesk.Revit.UI;
using Newtonsoft.Json.Linq;
using revit_mcp_sdk.API.Base;
using System;
using System.Collections.Generic;

namespace SampleCommandSet.Commands.Access
{
    /// <summary>
    /// Batch read parameters for elements.
    /// JSON-RPC method: get_parameters
    /// params: {
    ///   elementIds: string[],            // required, ElementId as string
    ///   paramNames?: string[]            // optional, return all parameters by name when omitted
    /// }
    /// returns: array of { elementId, parameters: [{ name, value, storageType, isReadOnly, hasValue }] }
    /// </summary>
    public class GetParametersCommand : ExternalEventCommandBase
    {
        private GetParametersEventHandler _handler => (GetParametersEventHandler)Handler;

        public override string CommandName => "get_parameters";

        public GetParametersCommand(UIApplication uiApp)
            : base(new GetParametersEventHandler(), uiApp)
        {
        }

        public override object Execute(JObject parameters, string requestId)
        {
            if (parameters == null)
                throw new ArgumentException("params cannot be null");

            var elementIds = parameters["elementIds"]?.ToObject<List<string>>();
            if (elementIds == null || elementIds.Count == 0)
                throw new ArgumentException("elementIds is required and cannot be empty");

            var paramNames = parameters["paramNames"]?.ToObject<List<string>>();

            _handler.ElementIds = elementIds;
            _handler.ParamNames = paramNames;

            if (!RaiseAndWaitForCompletion(20000))
                throw new TimeoutException("get_parameters timeout");

            return _handler.Result;
        }
    }
}
