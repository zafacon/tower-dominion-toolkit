using TowerDominion.Toolkit.Model;

namespace TowerDominion.Toolkit.Rng;

public sealed class CorrectiveRngPersistenceCoordinator
{
    private readonly CorrectiveRngLifecycle _lifecycle;
    private readonly ICorrectiveRngPersistenceStore _store;

    public CorrectiveRngPersistenceCoordinator(
        CorrectiveRngLifecycle lifecycle,
        ICorrectiveRngPersistenceStore store)
    {
        _lifecycle = lifecycle ?? throw new ArgumentNullException(nameof(lifecycle));
        _store = store ?? throw new ArgumentNullException(nameof(store));
    }

    public bool IsCorrectiveRequired(CorrectiveRngPersistencePaths paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        if (!_store.Exists(paths.ProvenancePath) || _lifecycle.EncodedGameId is not string id ||
            _lifecycle.NativeSeed is not int seed)
            return false;
        var provenance = CorrectiveRngProvenanceCodec.Deserialize(_store.ReadText(paths.ProvenancePath));
        return provenance.CorrectiveStateRequired &&
            CorrectiveRngProvenanceCodec.Validate(provenance, id, seed) == CorrectiveRngProvenanceValidation.Valid;
    }

    public void Activate(CorrectiveRngPersistencePaths paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        (string gameId, int nativeSeed, CorrectiveRngRunState run) = RequireAttached();

        byte[] nativeSave = ReadNativeSave(paths, gameId);

        // Activation is one-way for this run. Write the durable marker first so a crash
        // can never erase evidence that corrective state is now required.
        CorrectiveRngProvenance provenance =
            CorrectiveRngProvenanceCodec.MarkCorrective(gameId, nativeSeed);
        _store.WriteTextAtomic(paths.ProvenancePath, CorrectiveRngProvenanceCodec.Serialize(provenance));

        // The current native save generation must immediately receive a matching snapshot.
        PersistSnapshot(paths, gameId, nativeSeed, run, nativeSave);
    }

    public void PersistAfterNativeSave(CorrectiveRngPersistencePaths paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        if (!_lifecycle.CorrectiveRequested && !IsCorrectiveRequired(paths))
            return;

        (string gameId, int nativeSeed, CorrectiveRngRunState run) = RequireAttached();
        if (!IsCorrectiveRequired(paths))
        {
            Activate(paths);
            return;
        }
        PersistSnapshot(paths, gameId, nativeSeed, run, ReadNativeSave(paths, gameId));
    }

    private void PersistSnapshot(
        CorrectiveRngPersistencePaths paths,
        string gameId,
        int nativeSeed,
        CorrectiveRngRunState run,
        byte[] nativeSave)
    {
        CorrectiveRngSidecar sidecar = CorrectiveRngSidecarCodec.Create(
            gameId,
            nativeSeed,
            nativeSave,
            run.Manager.CaptureSnapshot());
        _store.WriteTextAtomic(paths.SidecarPath, CorrectiveRngSidecarCodec.Serialize(sidecar));
    }

    private byte[] ReadNativeSave(CorrectiveRngPersistencePaths paths, string gameId)
    {
        if (!_store.Exists(paths.NativeSavePath))
            throw new InvalidOperationException("Cannot persist corrective RNG without native Progress.gd.");
        byte[] bytes = _store.ReadBytes(paths.NativeSavePath);
        if (NativeSaveAssociation.Read(bytes) is { } association && association.Seed != gameId)
            throw new InvalidOperationException("Native Progress.gd belongs to another run.");
        return bytes;
    }

    private (string GameId, int NativeSeed, CorrectiveRngRunState Run) RequireAttached()
    {
        if (_lifecycle.Phase != CorrectiveRngLifecyclePhase.Attached ||
            string.IsNullOrWhiteSpace(_lifecycle.EncodedGameId) ||
            _lifecycle.NativeSeed is not int nativeSeed ||
            _lifecycle.Current is not CorrectiveRngRunState run)
        {
            throw new InvalidOperationException("Corrective RNG must be attached before it can be activated or persisted.");
        }

        return (_lifecycle.EncodedGameId, nativeSeed, run);
    }
}
