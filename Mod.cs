using Game;
using Game.Buildings;
using Game.Modding;
using UnityEngine;

[assembly: System.Reflection.AssemblyVersion("1.0.0.0")]
[assembly: System.Reflection.AssemblyFileVersion("1.0.1.0")]

namespace BuildingWarningControl
{
    public sealed class Mod : IMod
    {
        public void OnLoad(UpdateSystem updates)
        {
            updates.UpdateAt<WarningRecheckSystem>(SystemUpdatePhase.Modification1);
            updates.UpdateBefore<ZoneRecheckSystem, ZoneCheckSystem>(SystemUpdatePhase.ModificationEnd);
            Debug.Log("[BuildingWarningControl] Loaded v1.0.1, automatic pedestrian and zoning rechecks.");
        }

        public void OnDispose() { }
    }
}
