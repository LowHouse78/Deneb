using Deneb.Plugins.Abstractions;
using Deneb.Plugins.Pv.Mapping;
using Deneb.Plugins.Pv.Model;

namespace Deneb.Plugins.Pv.Wattpilot;

/// <summary>Meldet anderen Plugins, dass an der Wallbox gerade ein Auto lädt.</summary>
internal sealed class WattpilotChargingSignal(IWattpilotSource source) : IVehicleChargingSignal
{
    public bool IsCharging =>
        source.Current is { IsCurrent: true, Status: { } status }
        && PvLabels.VehicleState(status.CarState) == VehicleChargeState.Charging;
}
