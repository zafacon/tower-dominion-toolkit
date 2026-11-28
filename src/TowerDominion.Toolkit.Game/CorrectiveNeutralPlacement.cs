using MelonLoader;
using Il2CppNvizzio.Game.Enums;
using Il2CppNvizzio.Game.GamePlay.Zones;
using Il2CppNvizzio.Game.GamePlay.Zones.Coordinates;
using Il2CppNvizzio.Game.Services;
using TowerDominion.Toolkit.Rng;
using TowerDominion.Toolkit.Model;
using UnityEngine;

namespace TowerDominion.Toolkit.Game;

internal static class CorrectiveNeutralPlacement
{
    internal static NeutralPlacementOpportunity? Opportunity;
    internal static int? PositionX;
    internal static int? PositionY;
    internal static ZoneBasement? PlacementBasement;
    internal static int? IdentityIndex;
    internal static int? OrientationIndex;
    internal static TileBasement? CommittedTile;
    internal static GlobalizedTilePos? CommitWorldCell;
    private static IntPtr committedBasement;
    internal static int PositionComponent;
    internal static bool IdentityReturnedToNative;
    internal static bool PositionNeedsReroll = true;
    internal static float? ExistenceRoll;
    [ThreadStatic] internal static int ExistenceNativeDepth;
    [ThreadStatic] internal static int NativeSpawnDepth;
    private static float nextPersistenceCheck;
    private static string? observedSaveHash;
    private static bool persistencePending;

    internal static bool IsActive =>
        Opportunity is not null &&
        ToolkitMod.CorrectiveRng?.Phase == CorrectiveRngLifecyclePhase.Attached;

    internal static bool IsCommitted => IsActive && committedBasement != IntPtr.Zero && CommitWorldCell is not null;
    internal static bool HasValidatedTile => IsCommitted && CommittedTile != null;
    internal static void FallBackToNative(string reason)
    {
        MelonLogger.Warning($"[Toolkit RNG] Neutral placement fallback to native: {reason}");
        RunProfileTracker.Intervention("Corrective RNG fallback", reason);
        Complete();
        NeutralPreviewProbe.Pending = null;
        NeutralPreviewProbe.DestroyVisualPreview();
        RequestPersistence();
    }

    internal static bool MatchesCommit(ZoneBasement basement) =>
        IsCommitted && basement.Pointer == committedBasement;

    internal static void BeginOrRefresh(ZoneBasement basement)
    {
        CorrectiveRngLifecycle? lifecycle = ToolkitMod.CorrectiveRng;
        if (lifecycle is null || lifecycle.ActivationBlocked || lifecycle.Phase == CorrectiveRngLifecyclePhase.Detached)
            return;

        var rules = ToolkitMod.SavedGameplayRules;
        bool fullDiscovery = rules?.IsEnabled("full-discovery") == true;
        bool noDiscovery = rules?.IsEnabled("no-discovery") == true;

        CorrectiveRngRunState? run = lifecycle.Current;
        bool exists;
        if (fullDiscovery)
        {
            run = lifecycle.ActivateCorrective();
            exists = true;
        }
        else if (noDiscovery)
        {
            exists = false;
        }
        else
        {
            run = lifecycle.ActivateCorrective();
            ExistenceRoll ??= (float)(run.Manager.Resolve(RngCatalog.Neutral.Existence).NextDouble() * 100.0);
            var manager = Il2CppNvizzio.Core.Singleton.MonoSingleton<ZoneManager>.Instance;
            exists = manager != null && manager.currentNeutralOdds > ExistenceRoll.Value;
        }

        // A negative existence decision still consumes corrective RNG.
        if (lifecycle.CorrectiveRequested)
            RequestPersistence();

        if (!exists || run is null)
        {
            Opportunity = null;
            NeutralPreviewProbe.Pending = null;
            return;
        }

        // A new preview can be attached during native registration of the
        // preceding opportunity. Do not mutate its committed decision.
        if (Opportunity?.IsCommitted == true) return;
        Opportunity ??= new NeutralPlacementOpportunity(run.Manager);

        NeutralPositionDecision position;
        if (PositionNeedsReroll || Opportunity.CurrentPosition is not NeutralPositionDecision currentPosition ||
            !NeutralPreviewProbe.IsIntrinsicLocalCellValid(basement, currentPosition.XOffset, currentPosition.YOffset))
        {
            position = Opportunity.RecomputePosition(
                (x, y) => NeutralPreviewProbe.IsIntrinsicLocalCellValid(basement, x, y));
            PositionNeedsReroll = false;
        }
        else
        {
            // Position/Y is intrinsic toolkit state. Translation and rotation only
            // change its projection and must never feed back into the RNG decision.
            position = currentPosition;
        }

        PositionX = position.XOffset;
        PositionY = position.YOffset;
        PlacementBasement = basement;

        List<string> eligible = BuildEligible();
        IdentityIndex = Opportunity.ExposeIdentity(eligible.Count);
        Zone? previewZone = NeutralPreviewProbe.CurrentPreview;
        if (previewZone is null)
            throw new InvalidOperationException("Corrective neutral preview zone is unavailable");
        GlobalizedTilePos previewGlobal = NeutralPreviewProbe.LocalPreviewToGlobal(
            previewZone, position.XOffset, position.YOffset);
        NeutralPreviewProbe.Pending = new(
            0,
            basement.Pointer,
            previewGlobal.X,
            previewGlobal.Y,
            eligible[IdentityIndex.Value],
            0);

        RequestPersistence();
    }

    internal static void PrepareCommit(ZoneBasement basement)
    {
        if (!IsActive || Opportunity is null)
            return;

        if (PlacementBasement == null || PlacementBasement.Pointer != basement.Pointer)
            return;
        if (IsCommitted) return;

        List<string> eligible = BuildEligible();
        NeutralPlacementDecision decision = Opportunity.Commit(eligible.Count);
        IdentityIndex = decision.IdentityIndex;
        OrientationIndex = decision.OrientationIndex;
        PositionX = decision.Position.XOffset;
        PositionY = decision.Position.YOffset;

        if (PlacementBasement is null)
            throw new InvalidOperationException("Corrective neutral commit has no placement basement");

        RequestPersistence();
        PositionComponent = 0;
        IdentityReturnedToNative = false;
        CommittedTile = null;
        CommitWorldCell = null;
        committedBasement = IntPtr.Zero;
    }

    internal static void LatchCommitWorldCell(ZoneBasement basement)
    {
        if (!IsActive || PositionX is not int x || PositionY is not int y || PlacementBasement is null ||
            PlacementBasement.Pointer != basement.Pointer || IsCommitted)
            return;

        Zone? preview = NeutralPreviewProbe.CurrentPreview;
        if (preview is null)
            throw new InvalidOperationException("Corrective neutral preview is unavailable at commit latch");

        CommitWorldCell = NeutralPreviewProbe.LocalPreviewToGlobal(preview, x, y);
        committedBasement = basement.Pointer;
        MelonLogger.Msg(
            $"[Toolkit RNG] Neutral commit cell latched local=({x},{y}) angle={preview.Angle:F0} global=({CommitWorldCell.X},{CommitWorldCell.Y}).");
    }

    internal static void CaptureCommittedTile(ZoneBasement basement)
    {
        if (!MatchesCommit(basement) || PositionX is not int x || PositionY is not int y)
            return;

        Zone? zone = basement.Zone;
        if (zone is null)
            throw new InvalidOperationException("Corrective neutral committed basement has no zone");

        GlobalizedTilePos global = CommitWorldCell
            ?? throw new InvalidOperationException("Corrective neutral commit world cell was not latched before registration");
        var manager = Il2CppNvizzio.Core.Singleton.MonoSingleton<ZoneManager>.Instance;
        TileBasement? tile = manager?.GetTileBasementByGlobalizedTilePos(global);
        if (tile is null)
            throw new InvalidOperationException(
                $"Corrective neutral committed local tile ({x},{y}) did not resolve at global ({global.X},{global.Y})");
        if (!IsValidRegisteredTile(tile))
            throw new InvalidOperationException(
                $"Corrective neutral committed global tile ({global.X},{global.Y}) is invalid: free={tile.IsFree} height={tile.TileHeight}");

        CommittedTile = tile;
        MelonLogger.Msg(
            $"[Toolkit RNG] Neutral tile captured local=({x},{y}) angle={zone.Angle:F0} global=({global.X},{global.Y}) world=({tile.Transform.position.x:F2},{tile.Transform.position.y:F2},{tile.Transform.position.z:F2}).");
    }

    internal static bool IsValidRegisteredTile(TileBasement? tile)
    {
        if (tile == null || !tile.IsFree || tile.TileHeight <= 0) return false;
        var pos = tile.GlobalizedTilePos;
        var manager = Il2CppNvizzio.Core.Singleton.MonoSingleton<ZoneManager>.Instance;
        if (pos == null || manager == null) return false;
        // Native validity requires at least one free, raised orthogonal neighbor.
        foreach (var (dx, dy) in new[] { (-1, 0), (1, 0), (0, -1), (0, 1) })
        {
            var neighbor = manager.GetTileBasementByGlobalizedTilePos(new GlobalizedTilePos(pos.X + dx, pos.Y + dy));
            if (neighbor != null && neighbor.IsFree && neighbor.TileHeight > 0) return true;
        }
        return false;
    }

    internal static TileBasement? ResolveCommittedTile()
    {
        // Never replace the native selected tile with an invalid prediction.
        if (!HasValidatedTile || !IsValidRegisteredTile(CommittedTile)) return null;
        return CommittedTile;
    }

    internal static void Complete()
    {
        Opportunity = null;
        PositionX = PositionY = IdentityIndex = OrientationIndex = null;
        PlacementBasement = null;
        CommittedTile = null;
        CommitWorldCell = null;
        committedBasement = IntPtr.Zero;
        PositionComponent = 0;
        IdentityReturnedToNative = false;
        ExistenceRoll = null;
        PositionNeedsReroll = true;
    }

    internal static void RequestPersistence() => persistencePending = true;

    internal static void ResetPersistence()
    {
        persistencePending = false;
        observedSaveHash = null;
        nextPersistenceCheck = 0;
    }

    internal static void RefreshPersistenceIfNeeded()
    {
        CorrectiveRngLifecycle? lifecycle = ToolkitMod.CorrectiveRng;
        if (lifecycle is null || lifecycle.ActivationBlocked || lifecycle.Phase != CorrectiveRngLifecyclePhase.Attached ||
            !lifecycle.CorrectiveRequested || Time.unscaledTime < nextPersistenceCheck)
            return;

        nextPersistenceCheck = Time.unscaledTime + .5f;
        try
        {
            var paths = CorrectiveRngGamePersistencePaths.Resolve();
            if (!File.Exists(paths.NativeSavePath)) return;
            byte[] native = File.ReadAllBytes(paths.NativeSavePath);
            // Do not associate a snapshot with an incomplete or foreign save.
            var association = NativeSaveAssociation.Read(native);
            if (association == null || association.Seed != lifecycle.EncodedGameId) return;
            string hash = CorrectiveRngSidecarCodec.ComputeSha256(native);
            if (hash != observedSaveHash)
            {
                observedSaveHash = hash;
                return;
            }

            var coordinator = new CorrectiveRngPersistenceCoordinator(lifecycle, new FileCorrectiveRngPersistenceStore());
            if (!persistencePending && File.Exists(paths.SidecarPath) && coordinator.IsCorrectiveRequired(paths))
            {
                var sidecar = CorrectiveRngSidecarCodec.Deserialize(File.ReadAllText(paths.SidecarPath));
                if (sidecar.NativeSaveSha256 == hash && sidecar.EncodedGameId == lifecycle.EncodedGameId) return;
            }

            coordinator.PersistAfterNativeSave(paths);
            persistencePending = false;
            MelonLogger.Msg($"[Toolkit RNG] Corrective RNG checkpoint persisted: seed={association.Seed} round={association.Round}");
        }
        catch (Exception ex)
        {
            MelonLogger.Warning($"[Toolkit RNG] Corrective RNG persistence refresh failed: {ex.Message}");
        }
    }

    internal static List<string> BuildEligible()
    {
        var eligible = new List<string>();
        DiscoveryNeutralSelectionScope.Depth++;
        try
        {
            foreach (var id in NeutralsType.Keys)
            {
                if (Services.UnlockablesService.IsBuildingUnlocked(id) &&
                    Services.UnlockablesService.IsBuildingAvailableInDemo(id))
                    eligible.Add(id);
            }
        }
        finally
        {
            DiscoveryNeutralSelectionScope.Depth--;
        }
        return eligible;
    }
}
