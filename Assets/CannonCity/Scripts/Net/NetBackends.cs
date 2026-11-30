using System;
using System.Collections.Generic;
using UnityEngine;

namespace CannonCity
{
    /// <summary>One backend's four services, made together because they share a connection.</summary>
    public sealed class NetServices : IDisposable
    {
        public readonly INetBackend Backend;
        public readonly IMatchmaker Matchmaker;
        public readonly IIdentity Identity;
        public readonly IInvite Invite;

        public NetServices(INetBackend backend, IMatchmaker matchmaker, IIdentity identity, IInvite invite)
        {
            Backend = backend;
            Matchmaker = matchmaker;
            Identity = identity;
            Invite = invite;
        }

        public NetBackendKind Kind => Backend.Kind;

        public void Dispose()
        {
            Matchmaker?.Cancel();
            Backend?.Dispose();
        }
    }

    /// <summary>
    /// The backends compiled into this build. Each adapter assembly registers itself before the first scene loads
    /// ([RuntimeInitializeOnLoadMethod]), so the game never references an adapter directly: it asks for the kind in
    /// CannonSettings.netBackend and gets Local when that adapter is not in the build.
    /// </summary>
    public static class NetBackends
    {
        private static readonly Dictionary<NetBackendKind, Func<NetServices>> Factories = new Dictionary<NetBackendKind, Func<NetServices>>();

        public static void Register(NetBackendKind kind, Func<NetServices> factory)
        {
            if (factory != null) Factories[kind] = factory;
        }

        public static bool IsAvailable(NetBackendKind kind) => Factories.ContainsKey(kind);

        public static IEnumerable<NetBackendKind> Available => Factories.Keys;

        /// <summary>The wanted backend's services, or Local's when it is not in this build; null if none registered.</summary>
        public static NetServices Create(NetBackendKind wanted)
        {
            if (Factories.TryGetValue(wanted, out Func<NetServices> factory)) return factory();
            if (wanted != NetBackendKind.Local)
                Debug.LogWarning($"[CannonCity] Backend {wanted} is not in this build; using Local");
            return Factories.TryGetValue(NetBackendKind.Local, out factory) ? factory() : null;
        }
    }
}
