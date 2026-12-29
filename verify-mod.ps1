param([string]$GamePath = "${env:ProgramFiles(x86)}\Steam\steamapps\common\Cities Skylines II")
$ErrorActionPreference = 'Stop'
$managed = Join-Path $GamePath 'Cities2_Data/Managed'
$dll = Join-Path $PSScriptRoot 'dist/BuildingWarningControl/BuildingWarningControl.dll'
foreach ($name in 'Unity.Entities','UnityEngine.CoreModule','Colossal.Core','Game','Colossal.Mono.Cecil') {
    $null = [Reflection.Assembly]::LoadFrom((Join-Path $managed "$name.dll"))
}
$assembly = [Reflection.Assembly]::LoadFrom($dll)
$type = $assembly.GetType('BuildingWarningControl.WarningRecheckSystem', $true)
$system = [Activator]::CreateInstance($type)
$private = [Reflection.BindingFlags]'NonPublic,Instance'
$active = $type.GetField('active',$private).GetValue($system)
$due = $type.GetField('dueAt',$private).GetValue($system)
$work = $type.GetField('work',$private).GetValue($system)
$prepare = $type.GetMethod('PrepareWork',$private)
$attempt = $type.GetMethod('RecordAttempt',$private)
$keyType = $active.GetType().GenericTypeArguments[0]

function Check([bool]$ok, [string]$message) { if (!$ok) { throw $message } }
function Key([int]$index, [int]$version, [string]$kind) {
    $entity = New-Object Unity.Entities.Entity
    $entity.Index = $index
    $entity.Version = $version
    $warning = [Enum]::Parse($keyType.GenericTypeArguments[1],$kind)
    return [Activator]::CreateInstance($keyType,[object[]]@($entity,$warning))
}

# Exercise the release DLL's managed queue with synthetic entity IDs, without an ECS world.
$pedestrian = Key 42 1 'Pedestrian'
$zoning = Key 42 1 'Zoning'
$other = Key 43 1 'Pedestrian'
Check ($active.Add($pedestrian) -and !$active.Add($pedestrian)) 'Same building and warning kind must be deduplicated.'
$null = $active.Add($zoning)
$null = $active.Add($other)
$attempt.Invoke($system,@($pedestrian,100.0))
$attempt.Invoke($system,@($zoning,90.0))
$prepare.Invoke($system,@(399.0))
Check ($work.Count -eq 2 -and $work[0].Equals($zoning) -and $work[1].Equals($other)) 'Oldest eligible work must run first, and 299 seconds must still be on cooldown.'
$prepare.Invoke($system,@(400.0))
Check ($work.Count -eq 3 -and $work[2].Equals($pedestrian)) 'An active warning must be eligible at 300 seconds.'
$null = $active.Remove($pedestrian)
$prepare.Invoke($system,@(401.0))
Check (!$due.ContainsKey($pedestrian) -and $due.ContainsKey($zoning)) 'Resolving one warning should remove only its cooldown.'
$null = $active.Add($pedestrian)
$prepare.Invoke($system,@(402.0))
Check ($work.Contains($pedestrian)) 'A warning that clears and returns should be eligible again.'
$attempt.Invoke($system,@($pedestrian,402.0))
$null = $active.Remove($pedestrian)
$recycled = Key 42 2 'Pedestrian'
$null = $active.Add($recycled)
$prepare.Invoke($system,@(403.0))
Check ($work.Contains($recycled) -and !$due.ContainsKey($pedestrian)) 'An entity with a recycled index must not inherit the old cooldown.'

# A newer group of low-index entities arrives every scan. Unattempted high-index
# warnings and eligible retries must both retain their place in the backlog.
$active.Clear()
$old = Key 5000 1 'Pedestrian'
$retry = Key 5001 1 'Zoning'
$null = $active.Add($retry)
$attempt.Invoke($system,@($retry,210.0))
foreach ($i in 1..8) { $null = $active.Add((Key $i 1 'Zoning')) }
$null = $active.Add($old)
$prepare.Invoke($system,@(500.0))
Check ($work.Count -eq 8 -and !$work.Contains($old) -and !$work.Contains($retry)) 'The batch must stop at eight eligible warnings.'
foreach ($key in $work) { $attempt.Invoke($system,@($key,500.0)) }
foreach ($i in 9..16) { $null = $active.Add((Key $i 1 'Zoning')) }
$prepare.Invoke($system,@(520.0))
Check ($work.Count -eq 8 -and $work[0].Equals($old) -and $work[1].Equals($retry)) 'New warnings starved earlier checks or overdue retries.'
Check ($due.Count -eq $active.Count) 'Inactive warning deadlines were retained.'
$preload = $type.GetMethod('OnGamePreload',$private)
$lifecycle = [object[]]@($preload.GetParameters() | ForEach-Object { [Enum]::ToObject($_.ParameterType,0) })
$preload.Invoke($system,$lifecycle)
Check (!$work.Count -and !$due.Count -and !$active.Count) 'A new city must not inherit warning history.'
$zoneType = $assembly.GetType('BuildingWarningControl.ZoneRecheckSystem',$true)
$zoneSystem = [Activator]::CreateInstance($zoneType)
$pending = $zoneType.GetField('pending',$private).GetValue($zoneSystem)
$null = $pending.Add($pedestrian.Item1)
$zoneType.GetMethod('OnGamePreload',$private).Invoke($zoneSystem,$lifecycle)
Check (!$pending.Count) 'A new city must not inherit pending zone checks.'
Write-Output 'Passed managed queue checks for duplicates, separate warning kinds, cooldown, fairness, recycled entities and city changes.'

function Calls($method) {
    foreach ($instruction in $method.Body.Instructions) {
        if ($instruction.Operand -is [Colossal.Mono.Cecil.MethodReference]) { $instruction.Operand }
    }
}
function Method($module, [string]$owner, [string]$name) {
    $found = @($module.GetType($owner).Methods | Where-Object Name -eq $name)
    if ($found.Count -ne 1) { throw "Expected one $owner.$name in $($module.Name)." }
    return $found[0]
}
function PhaseOf($method, [string]$registration, [string[]]$types) {
    foreach ($instruction in $method.Body.Instructions) {
        $call = $instruction.Operand
        if ($call -isnot [Colossal.Mono.Cecil.GenericInstanceMethod] -or $call.DeclaringType.FullName -ne 'Game.UpdateSystem' -or
            $call.Name -ne $registration -or (($call.GenericArguments.FullName -join ',') -ne ($types -join ','))) { continue }
        $phase = $instruction.Previous
        if ($phase.OpCode.Name -in 'ldc.i4','ldc.i4.s') { return [int]$phase.Operand }
        if ($phase.OpCode.Name -match '^ldc\.i4\.(\d)$') { return [int]$Matches[1] }
        throw "Unsupported update phase at $($call.FullName)"
    }
    throw "Missing $registration registration for $($types -join ', ')"
}

$game = [Colossal.Mono.Cecil.ModuleDefinition]::ReadModule((Join-Path $managed 'Game.dll'))
$mod = [Colossal.Mono.Cecil.ModuleDefinition]::ReadModule($dll)
try {
    $order = Method $game 'Game.Common.SystemOrder' 'Initialize'
    $load = Method $mod 'BuildingWarningControl.Mod' 'OnLoad'
    $scan = PhaseOf $load 'UpdateAt' @($type.FullName)
    $zoningPhase = PhaseOf $load 'UpdateBefore' @('BuildingWarningControl.ZoneRecheckSystem','Game.Buildings.ZoneCheckSystem')
    $cells = PhaseOf $order 'UpdateAt' @('Game.Zones.CellCheckSystem')
    $zones = PhaseOf $order 'UpdateAt' @('Game.Buildings.ZoneCheckSystem')
    $spawnLanes = PhaseOf $order 'UpdateAt' @('Game.Objects.SpawnLocationConnectionSystem')
    $routeLanes = PhaseOf $order 'UpdateAt' @('Game.Routes.WaypointConnectionSystem')
    $connections = PhaseOf $order 'UpdateAt' @('Game.Net.ConnectionWarningSystem')
    Check ($scan -lt $spawnLanes -and $scan -lt $routeLanes -and $spawnLanes -lt $connections -and
        $routeLanes -lt $connections -and $cells -lt $zoningPhase -and $zoningPhase -eq $zones) 'Rechecks must go to the matching vanilla systems in the correct modification phases.'
    $query = Calls (Method $game 'Game.Net.ConnectionWarningSystem' 'OnCreate')
    foreach ($name in 'Game.Common.Updated','Game.Objects.SpawnLocation','Game.Routes.TakeoffLocation') {
        Check ([bool]($query | Where-Object { $_.Name -eq 'ReadOnly' -and $_.GenericArguments.FullName -contains $name })) "Vanilla connection query no longer accepts $name."
    }
    $bounds = Method $game 'Game.Zones.UpdateCollectSystem' 'GetUpdatedBounds'
    Check (($bounds.Parameters.ParameterType.FullName -join ',') -eq 'System.Boolean,Unity.Jobs.JobHandle&' -and
        [bool]((Calls $bounds) | Where-Object Name -eq 'set_isUpdated')) 'The writable zone bounds contract changed.'

    $all = foreach ($entry in $mod.GetTypes()) {
        foreach ($m in $entry.Methods) { if ($m.HasBody) { Calls $m } }
    }
    $updates = Calls (Method $mod $type.FullName 'OnUpdate')
    $collect = @(Calls (Method $mod $type.FullName 'CollectWarnings'))
    Check ($collect.Name -contains 'CompleteDependency' -and $collect.Name -contains 'ToArchetypeChunkArray' -and
        $collect.Name -notcontains 'ToEntityArray' -and $collect.Name -notcontains 'GetComponentData') 'Warning scan must read synchronized icon columns in place.'
    foreach ($component in 'Game.Notifications.Icon','Game.Common.Owner','Game.Prefabs.PrefabRef','Game.Common.Deleted','Game.Tools.Temp') {
        $declaration = $game.GetType($component)
        Check ($declaration -and $declaration.Interfaces.InterfaceType.Name -notcontains 'IEnableableComponent') "Recheck the icon query for enabled masks on $component."
    }
    Check ([bool]($updates | Where-Object Name -eq 'PrepareWork')) 'Warning scan must use the tested scheduler.'
    Check ([bool]($updates | Where-Object Name -eq 'RecordAttempt')) 'Recheck attempts must start the tested cooldown.'
    foreach ($owner in 'BuildingWarningControl.PedestrianRecheck','BuildingWarningControl.ZoneRecheckSystem') {
        Check ([bool]($updates | Where-Object { $_.Name -eq 'Request' -and $_.DeclaringType.FullName -eq $owner })) "Warning scan does not call $owner.Request."
    }
    $zoneCalls = Calls (Method $mod 'BuildingWarningControl.ZoneRecheckSystem' 'OnUpdate')
    Check ([bool]($zoneCalls | Where-Object Name -eq 'GetUpdatedBounds') -and
        [bool]($zoneCalls | Where-Object Name -eq 'AddBoundsWriter')) 'Zoning rechecks must use the game-owned bounds channel.'
    $entranceCalls = Calls (Method $mod 'BuildingWarningControl.PedestrianRecheck' 'Request')
    Check ([bool]($entranceCalls | Where-Object { $_.Name -eq 'AddComponent' -and
        $_.GenericArguments.FullName -contains 'Game.Common.Updated' })) 'Pedestrian rechecks must request a vanilla entrance update.'
    foreach ($call in $all) {
        $owner = $call.DeclaringType.FullName
        $ecsWrite = $owner -match '^Unity\.Entities\.(EntityManager|EntityCommandBuffer)' -and
            $call.Name -match '^(Remove|Destroy|CreateEntity|Instantiate|SetComponent|AddComponent|AddBuffer|SetBuffer|AppendToBuffer)'
        $addsUpdate = $call.Name -eq 'AddComponent' -and ($call.GenericArguments.FullName -contains 'Game.Common.Updated')
        if ($owner -eq 'Game.Notifications.IconCommandBuffer' -or ($ecsWrite -and !$addsUpdate)) {
            throw "Unexpected mutation of warning, placement or entity state in $($call.FullName)"
        }
    }
    Write-Output 'Passed installed game phase, entrance marker and writable zone bounds checks and release DLL mutation guards.'
} finally {
    $mod.Dispose()
    $game.Dispose()
}
