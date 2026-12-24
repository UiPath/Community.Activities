using System;
using System.Collections.Generic;
using System.Reflection;
using TelemetryClient.Contracts;
using TelemetryClient.Contracts.Outlets;
using TelemetryClient.Implementations.Configuration.Model;
using TelemetryClient.Implementations.Serialization;
using UiPath.Shared.Telemetry;
using UiPath.Shared.Telemetry.Contracts;
using UiPath.Shared.Telemetry.Services;

namespace UiPath.Database.Tests.Utils
{
    /// <summary>
    /// Records the telemetry the Database activities send, as the text that would leave the process.
    /// The handler is the one the package selects for itself; only the service behind it is replaced, until disposal.
    /// </summary>
    internal sealed class TelemetryRecorder : IDisposable
    {
        private static readonly FieldInfo s_serviceField = typeof(DefaultActivityTelemetryHandler)
            .GetField("_runtimeTelemetryService", BindingFlags.Instance | BindingFlags.NonPublic);

        // The telemetry client creates the outlet itself, so the outlet can only reach the recorder through a static.
        private static TelemetryRecorder s_current;

        private readonly TelemetrySerializer _serializer = new TelemetrySerializer();
        private readonly object _previousService;

        public TelemetryRecorder()
        {
            Handler = RuntimeTelemetryService.GetActivityTelemetryHandler();
            _previousService = s_serviceField.GetValue(Handler);
            s_serviceField.SetValue(Handler, new RecordingService());
            s_current = this;
        }

        public IActivityTelemetryHandler Handler { get; }

        /// <summary>The error events, serialized.</summary>
        public List<string> Events { get; } = new List<string>();

        /// <summary>The activity executions, serialized.</summary>
        public List<string> Operations { get; } = new List<string>();

        public void Dispose()
        {
            s_current = null;
            s_serviceField.SetValue(Handler, _previousService);
        }

        private sealed class RecordingService : TelemetryServiceBase
        {
            private readonly TelemetryClientBuilder.TelemetryClient _client = CreateClient();

            public override bool IsEnabled => true;

            protected override IOperation TrackOperationInternal(BasicOperation operation) => _client.StartOperation(operation);

            protected override IOperation TrackExecutionOperationInternal(ExecutionOperation data) => _client.StartOperation(data);

            protected override void TrackEventInternal(BasicEvent basicEvent) => _client.TrackEvent(basicEvent);

            // Same configuration as TelemetryProvider.GetTelemetryClient, with the recording outlet.
            private static TelemetryClientBuilder.TelemetryClient CreateClient()
            {
                const string outletName = "Recording";
                var configuration = new TelemetryConfiguration
                {
                    IsEnabled = true,
                    ApplicationName = TelemetryCommon.Assembly,
                    Outlets = new List<OutletConfiguration> { new RecordingOutletConfiguration { Name = outletName } }
                };
                configuration.Containers.Add(new TelemetryConfigurationContainer
                {
                    Name = TelemetryCommon.DefaultContainer,
                    DefaultEventOutlet = outletName,
                    DefaultOperationOutlet = outletName
                });

                return new TelemetryClientBuilder().WithConfig(configuration).Build();
            }
        }

        [OutletType(typeof(RecordingOutlet))]
        internal sealed class RecordingOutletConfiguration : OutletConfiguration
        {
        }

        internal sealed class RecordingOutlet : IOutlet
        {
            public RecordingOutlet(RecordingOutletConfiguration configuration)
            {
                Name = configuration.Name;
            }

            public string Name { get; }

            public Outlet<IOperation> PushOperation => operation => s_current?.Operations.Add(s_current._serializer.Serialize(operation));

            public Outlet<IEvent> PushEvent => telemetryEvent => s_current?.Events.Add(s_current._serializer.Serialize(telemetryEvent));
        }
    }
}
