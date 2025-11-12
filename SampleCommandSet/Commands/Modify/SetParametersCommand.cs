using Autodesk.Revit.UI;
using Newtonsoft.Json.Linq;
using revit_mcp_sdk.API.Base;
using System;
using System.Collections.Generic;

namespace SampleCommandSet.Commands.Modify
{
    /// <summary>
    /// Batch write element parameters.
    /// JSON-RPC method: set_parameters
    /// params: {
    ///   updates: [ { elementId: string, parameters: [ { name: string, value: any } ] } ],
    ///   dryRun?: bool
    /// }
    /// returns: summary and per-element results
    /// </summary>
    public class SetParametersCommand : ExternalEventCommandBase
    {
        private SetParametersEventHandler _handler => (SetParametersEventHandler)Handler;

        public override string CommandName => "set_parameters";

        public SetParametersCommand(UIApplication uiApp)
            : base(new SetParametersEventHandler(), uiApp)
        {
        }

        public override object Execute(JObject parameters, string requestId)
        {
            if (parameters == null)
                throw new ArgumentException("params cannot be null");

            var updates = parameters["updates"]?.ToObject<List<SetParametersEventHandler.ElementUpdate>>();
            if (updates == null || updates.Count == 0)
                throw new ArgumentException("updates is required and cannot be empty");

            bool dryRun = parameters["dryRun"]?.Value<bool>() ?? false;

            _handler.Updates = updates;
            _handler.DryRun = dryRun;

            if (!RaiseAndWaitForCompletion(30000))
                throw new TimeoutException("set_parameters timeout");

            return _handler.Result;
        }
    }
}
