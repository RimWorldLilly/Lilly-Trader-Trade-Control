using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Lilly;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace Lilly.TraderTradeControl
{
    internal static class OtherTraderRemovalUtility
    {
        private static readonly HashSet<string> WarnedUnsupportedTypes =
            new HashSet<string>(StringComparer.Ordinal);

        public static bool IsRemovalSupported(object entity)
        {
            // Protected built-in owners are not valid physical-removal targets.
            return (entity is PassingShip && !(entity is TradeShip)) ||
                   (entity is WorldObject && !(entity is Caravan) && !(entity is Settlement)) ||
                   (entity is Thing && !(entity is Pawn));
        }

        private static bool IsProtectedTraderEntity(ITrader trader, object entity)
        {
            // Check both references because a third-party patch may provide a wrapper
            // ITrader separately from the object whose lifecycle would be destroyed.
            return trader is Pawn || entity is Pawn ||
                   trader is Caravan || entity is Caravan ||
                   trader is TradeShip || entity is TradeShip ||
                   trader is Settlement || entity is Settlement;
        }

        public static bool TryRemove(ITrader trader, object entity)
        {
            // Never read ITrader.TraderName here: Pawn.TraderName may throw when
            // a modded or stale trader has incomplete internal data.
            string traderName = entity?.GetType().Name ?? "Unknown";
            try
            {
                // Final safety boundary: protected runtime entities never reach
                // metadata-based classification or generic destruction.
                if (trader == null || entity == null || IsProtectedTraderEntity(trader, entity))
                    return false;

                if (!TradeFilterManager.IsOtherTraderRemoved(trader))
                    return false;

                if (entity is PassingShip passingShip)
                {
                    if (passingShip.Departed)
                        return true;
                    if (passingShip.passingShipManager == null)
                        return false;

                    passingShip.Depart();
                    MyLog.Debug("Removed unclassified passing trader entity '" + traderName + "'.");
                    return true;
                }

                if (entity is WorldObject worldObject)
                {
                    if (worldObject.Destroyed)
                        return true;

                    worldObject.Destroy();
                    MyLog.Debug("Removed unclassified world trader entity '" + traderName + "'.");
                    return true;
                }

                if (entity is Thing thing)
                {
                    if (thing.Destroyed)
                        return true;

                    thing.Destroy(DestroyMode.Vanish);
                    MyLog.Debug("Removed unclassified thing trader entity '" + traderName + "'.");
                    return true;
                }

                string typeName = entity.GetType().FullName ?? entity.GetType().Name;
                if (WarnedUnsupportedTypes.Add(typeName))
                {
                    MyLog.Warning("Other trader entity '" + traderName + "' uses unsupported owner type '"
                        + typeName + "'. It cannot be physically removed through a generic lifecycle; its trade window remains available.");
                }
            }
            catch (Exception exception)
            {
                MyLog.Error("Failed to classify or remove other trader entity '" + traderName + "'.");
                MyLog.Error(exception);
            }

            return false;
        }
    }

    public sealed class OtherTraderCleanupWorldComponent : WorldComponent
    {
        private int nextCleanupTick;
        private readonly List<KeyValuePair<ITrader, object>> pendingCandidates =
            new List<KeyValuePair<ITrader, object>>();

        public int PendingCandidateCount => pendingCandidates.Count;

        public OtherTraderCleanupWorldComponent(World world) : base(world)
        {
        }

        public override void FinalizeInit(bool fromLoad)
        {
            base.FinalizeInit(fromLoad);
            nextCleanupTick = 0;
            CleanupNow();
        }

        public override void WorldComponentTick()
        {
            base.WorldComponentTick();

            ProcessPendingCandidates();

            TraderTradeControlSettings settings = TraderTradeControlMod.CurrentSettings;
            if (settings == null || !settings.removeOtherTraders || Find.TickManager == null)
                return;

            int currentTick = Find.TickManager.TicksGame;
            if (currentTick < nextCleanupTick)
                return;

            settings.NormalizeNumericSettings();
            nextCleanupTick = currentTick + settings.otherTraderCleanupIntervalTicks;
            CleanupNow();
        }

        public void NotifySettingsChanged()
        {
            TraderTradeControlSettings settings = TraderTradeControlMod.CurrentSettings;
            if (settings == null)
                return;
            settings.NormalizeNumericSettings();
            int currentTick = Find.TickManager?.TicksGame ?? 0;
            nextCleanupTick = currentTick + settings.otherTraderCleanupIntervalTicks;
        }

        public void QueueCandidate(ITrader trader, object entity)
        {
            if (trader == null || entity == null)
                return;

            if (!pendingCandidates.Any(candidate => ReferenceEquals(candidate.Value, entity)))
                pendingCandidates.Add(new KeyValuePair<ITrader, object>(trader, entity));
        }

        private int ProcessPendingCandidates()
        {
            if (pendingCandidates.Count == 0)
                return 0;

            List<KeyValuePair<ITrader, object>> candidates =
                new List<KeyValuePair<ITrader, object>>(pendingCandidates);
            pendingCandidates.Clear();

            int removed = 0;
            foreach (KeyValuePair<ITrader, object> candidate in candidates)
            {
                if (OtherTraderRemovalUtility.TryRemove(candidate.Key, candidate.Value))
                    removed++;
            }
            return removed;
        }

        public int CleanupNow()
        {
            TraderTradeControlSettings settings = TraderTradeControlMod.CurrentSettings;
            if (settings == null || !settings.removeOtherTraders)
                return 0;

            int removed = ProcessPendingCandidates();
            List<WorldObject> worldObjects = world?.worldObjects?.AllWorldObjects?.ToList();
            if (worldObjects != null)
            {
                foreach (WorldObject worldObject in worldObjects)
                {
                    if (worldObject is ITrader trader &&
                        OtherTraderRemovalUtility.TryRemove(trader, worldObject))
                        removed++;
                }
            }

            List<Map> maps = Find.Maps?.ToList();
            if (maps != null)
            {
                foreach (Map map in maps)
                {
                    if (map == null)
                        continue;

                    List<PassingShip> ships = map.passingShipManager?.passingShips?.ToList();
                    if (ships != null)
                    {
                        foreach (PassingShip ship in ships)
                        {
                            if (ship is ITrader trader &&
                                OtherTraderRemovalUtility.TryRemove(trader, ship))
                                removed++;
                        }
                    }

                    List<Thing> things = map.listerThings?.AllThings?.ToList();
                    if (things != null)
                    {
                        foreach (Thing thing in things)
                        {
                            if (thing is ITrader trader &&
                                OtherTraderRemovalUtility.TryRemove(trader, thing))
                                removed++;
                        }
                    }
                }
            }

            MyLog.Debug("Other trader cleanup scan removed " + removed + " entities.");
            return removed;
        }
    }

    [HarmonyPatch(typeof(WorldObjectsHolder), nameof(WorldObjectsHolder.Add), new[] { typeof(WorldObject) })]
    internal static class WorldObjectsHolder_Add_RemoveOtherTraders
    {
        [HarmonyPostfix]
        private static void Postfix(WorldObject o)
        {
            if (o is ITrader trader)
                OtherTraderRemovalUtility.TryRemove(trader, o);
        }
    }

    [HarmonyPatch(typeof(PassingShipManager), nameof(PassingShipManager.AddShip), new[] { typeof(PassingShip) })]
    internal static class PassingShipManager_AddShip_RemoveOtherTraders
    {
        [HarmonyPostfix]
        private static void Postfix(PassingShip vis)
        {
            if (vis is ITrader trader)
                OtherTraderRemovalUtility.TryRemove(trader, vis);
        }
    }

    [HarmonyPatch(typeof(Thing), nameof(Thing.SpawnSetup), new[] { typeof(Map), typeof(bool) })]
    internal static class Thing_SpawnSetup_RemoveOtherTraders
    {
        [HarmonyPostfix]
        private static void Postfix(Thing __instance)
        {
            if (__instance is ITrader trader)
                Find.World?.GetComponent<OtherTraderCleanupWorldComponent>()?
                    .QueueCandidate(trader, __instance);
        }
    }
}
