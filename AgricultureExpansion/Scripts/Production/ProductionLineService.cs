#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using AgricultureExpansion.Integration;
using AgricultureExpansion.Models;

namespace AgricultureExpansion.Production
{
    public enum AgriRequirementKind
    {
        WaterSupply = 0,
        NutrientSupply = 1,
        WaterTrough = 2,
        FeedTrough = 3,
        MilkingStation = 4,
        ButcheryStation = 5,
        WasherWaterOrUpstream = 6,
        ProcessingLineConnection = 7,
        CompostConnection = 8
    }

    public struct StationConnectionFlags
    {
        public bool HasWaterSupply;
        public bool HasNutrientSupply;
        public bool HasFeedTrough;
        public bool HasWaterTrough;
        public bool HasMilkingStation;
        public bool HasButcheryStation;
        public bool HasUpstreamOrClusterProducer;
        public bool HasAdjacentStorage;
        public bool HasDirectUpstreamBelt;
        public bool HasDirectDownstreamBelt;
        public bool HasPipeSupport;
    }

    /// <summary>
    /// Computes physical modular connectivity between placed farm/processing stations, conveyors,
    /// piped tanks/mixers, livestock troughs/milkers/butcheries, and native game storage shelves.
    /// Enforces mandatory production-line adjacency and executes atomic inline product handoffs.
    /// </summary>
    public static class ProductionLineService
    {
        public const int MaxInlineBufferCapacity = 40;
        public const float MaxBeltPortGapMeters = 1.15f;
        /// <summary>
        /// Green perimeter zone padding around main objects (pens, crop racks, processing machines).
        /// Required support items (e.g., water/feed troughs, water/nutrient tanks) placed anywhere
        /// around the main object inside this green zone satisfy the requirement.
        /// </summary>
        public const float SupportZonePaddingMeters = 1.65f;
        public const float MaxPhysicalTouchGapMeters = SupportZonePaddingMeters;
        /// <summary>
        /// Generous nearby radius for auxiliary stations that don't need to sit right against a pen
        /// (e.g., Milking Machine / Milk Tank for dairy cows, Butchery Station for meat cattle & pigs).
        /// </summary>
        public const float MaxNearbyStationDistanceMeters = 7.50f;
        public const float MaxPipeCoupleDistanceMeters = 2.85f;
        public const float MaxStorageDischargeDistanceMeters = 2.60f;
        private const int MaxConveyorBridgeHops = 6;

        private sealed class NodePose
        {
            public PlacedStationSnapshot Snapshot { get; }
            public EquipmentDefinition? Def { get; }
            public double InX { get; }
            public double InZ { get; }
            public double OutX { get; }
            public double OutZ { get; }
            public double RightX { get; }
            public double RightZ { get; }
            public double HalfX { get; }
            public double HalfZ { get; }
            public bool HasBeltIn { get; }
            public bool HasBeltOut { get; }
            public bool HasPipeIn { get; }
            public bool HasPipeOut { get; }
            public bool IsConveyor { get; }
            public bool IsOutputSink { get; }

            public NodePose(PlacedStationSnapshot snap, EquipmentDefinition? def)
            {
                Snapshot = snap;
                Def = def;

                double width = Math.Max(0.6, def?.FootprintWidth ?? EstimateDefaultWidth(snap.EquipmentId));
                double depth = Math.Max(0.5, def?.FootprintDepth ?? EstimateDefaultDepth(snap.EquipmentId));
                double halfW = width * 0.5;
                double halfD = depth * 0.5;

                double rad = snap.RotationY * (Math.PI / 180.0);
                RightX = Math.Cos(rad);
                RightZ = -Math.Sin(rad);

                bool rotated90 = Math.Abs(Math.Sin(rad)) > 0.70710678;
                HalfX = rotated90 ? halfD : halfW;
                HalfZ = rotated90 ? halfW : halfD;

                InX = snap.PositionX - RightX * halfW;
                InZ = snap.PositionZ - RightZ * halfW;
                OutX = snap.PositionX + RightX * halfW;
                OutZ = snap.PositionZ + RightZ * halfW;

                IsConveyor = string.Equals(snap.EquipmentId, "conveyor_belt", StringComparison.OrdinalIgnoreCase);
                IsOutputSink = snap.Kind == StationKind.Storage ||
                               string.Equals(snap.EquipmentId, "loading_station", StringComparison.OrdinalIgnoreCase);

                HasBeltIn = def?.HasBeltIn ?? (IsConveyor || snap.Kind == StationKind.ProcessingMachine);
                HasBeltOut = def?.HasBeltOut ?? (IsConveyor || snap.Kind == StationKind.ProcessingMachine ||
                                                 snap.Kind == StationKind.CropStation || snap.Kind == StationKind.OrchardStation ||
                                                 snap.Kind == StationKind.LivestockPen);
                HasPipeIn = def?.HasPipeIn ?? (snap.Kind == StationKind.CropStation || snap.Kind == StationKind.OrchardStation);
                HasPipeOut = def?.HasPipeOut ?? IsPipeProvider(snap.EquipmentId);
            }
        }

        private static double ComputeEdgeGap(NodePose a, NodePose b)
        {
            double gapX = Math.Max(0.0, Math.Abs(a.Snapshot.PositionX - b.Snapshot.PositionX) - (a.HalfX + b.HalfX));
            double gapZ = Math.Max(0.0, Math.Abs(a.Snapshot.PositionZ - b.Snapshot.PositionZ) - (a.HalfZ + b.HalfZ));
            return Math.Sqrt(gapX * gapX + gapZ * gapZ);
        }

        public static bool IsRecipeCompatibleWithMachine(RecipeDefinition recipe, string equipmentId)
        {
            if (string.IsNullOrWhiteSpace(equipmentId))
                return false;

            if (string.Equals(recipe.MachineId, equipmentId, StringComparison.OrdinalIgnoreCase))
                return true;

            if (recipe.CompatibleMachineIds != null)
            {
                for (int i = 0; i < recipe.CompatibleMachineIds.Count; i++)
                {
                    if (string.Equals(recipe.CompatibleMachineIds[i], equipmentId, StringComparison.OrdinalIgnoreCase))
                        return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Evaluates physical production-line cluster connections for a single placed instance
        /// (shared by both Big Ambitions' native FurnitureRequirement warning icons and simulation).
        /// </summary>
        public static bool EvaluateItemClusterConnections(
            string targetInstanceId,
            IReadOnlyList<PlacedStationSnapshot> placed,
            FarmConfigDatabase config,
            out StationConnectionFlags flags)
        {
            flags = default;
            if (string.IsNullOrWhiteSpace(targetInstanceId) || placed == null || placed.Count == 0)
                return false;

            var poses = placed
                .Where(p => p.HasWorldTransform)
                .Select(p => new NodePose(p, config.GetEquipment(p.EquipmentId)))
                .ToList();

            int targetIdx = poses.FindIndex(p => string.Equals(p.Snapshot.InstanceId, targetInstanceId, StringComparison.OrdinalIgnoreCase));
            if (targetIdx < 0)
                return false;

            BuildSpatialLinks(
                poses,
                out var directNext,
                out var adj,
                out var outputSinks,
                out var upstreamMap,
                out var downstreamMap);

            var targetNode = poses[targetIdx];
            flags.HasDirectUpstreamBelt = upstreamMap.ContainsKey(targetNode.Snapshot.InstanceId);
            flags.HasDirectDownstreamBelt = downstreamMap.ContainsKey(targetNode.Snapshot.InstanceId);
            flags.HasPipeSupport = CountPipeSupportsForNode(targetNode, poses) > 0;

            var cluster = CollectClusterBfs(targetIdx, poses, adj);
            AggregateClusterFlags(
                cluster,
                poses,
                outputSinks,
                stationById: null,
                config: config,
                out flags.HasWaterSupply,
                out flags.HasNutrientSupply,
                out flags.HasFeedTrough,
                out flags.HasWaterTrough,
                out flags.HasMilkingStation,
                out flags.HasButcheryStation,
                out flags.HasAdjacentStorage,
                out int nonStorageProducerCount);

            flags.HasUpstreamOrClusterProducer = flags.HasDirectUpstreamBelt ||
                                                 nonStorageProducerCount >= 2 ||
                                                 (cluster.Count >= 2 && cluster.Any(cIdx => poses[cIdx].IsConveyor));

            ApplyNearbyAuxiliaryStationChecks(
                targetNode,
                poses,
                stationById: null,
                config: config,
                ref flags.HasMilkingStation,
                ref flags.HasButcheryStation,
                ref flags.HasUpstreamOrClusterProducer);
            return true;
        }

        /// <summary>
        /// Batch-evaluates connection flags for ALL placed stations in a single O(N^2) spatial pass,
        /// avoiding redundant graph rebuilds when Big Ambitions checks FurnitureRequirements for every item in a building.
        /// </summary>
        public static void EvaluateAllClusterConnections(
            IReadOnlyList<PlacedStationSnapshot> placed,
            FarmConfigDatabase config,
            Dictionary<string, StationConnectionFlags> results)
        {
            results.Clear();
            if (placed == null || placed.Count == 0)
                return;

            var poses = new List<NodePose>(placed.Count);
            for (int i = 0; i < placed.Count; i++)
            {
                if (placed[i].HasWorldTransform)
                    poses.Add(new NodePose(placed[i], config.GetEquipment(placed[i].EquipmentId)));
            }
            if (poses.Count == 0)
                return;

            BuildSpatialLinks(
                poses,
                out _,
                out var adj,
                out var outputSinks,
                out var upstreamMap,
                out var downstreamMap);

            var visited = new bool[poses.Count];
            for (int start = 0; start < poses.Count; start++)
            {
                if (visited[start] || poses[start].IsOutputSink)
                    continue;

                var cluster = CollectClusterBfs(start, poses, adj);
                for (int i = 0; i < cluster.Count; i++)
                    visited[cluster[i]] = true;

                AggregateClusterFlags(
                    cluster,
                    poses,
                    outputSinks,
                    stationById: null,
                    config: config,
                    out bool hasWaterSupply,
                    out bool hasNutrientSupply,
                    out bool hasFeedTrough,
                    out bool hasWaterTrough,
                    out bool hasMilking,
                    out bool hasButchery,
                    out bool hasAdjacentStorage,
                    out int nonStorageProducerCount);

                bool clusterHasConveyor = false;
                if (cluster.Count >= 2)
                {
                    for (int ci = 0; ci < cluster.Count; ci++)
                    {
                        if (poses[cluster[ci]].IsConveyor)
                        {
                            clusterHasConveyor = true;
                            break;
                        }
                    }
                }

                for (int i = 0; i < cluster.Count; i++)
                {
                    var node = poses[cluster[i]];
                    string id = node.Snapshot.InstanceId;
                    bool directUp = upstreamMap.ContainsKey(id);
                    bool directDown = downstreamMap.ContainsKey(id);
                    bool pipeSup = CountPipeSupportsForNode(node, poses) > 0;

                    var f = new StationConnectionFlags
                    {
                        HasWaterSupply = hasWaterSupply,
                        HasNutrientSupply = hasNutrientSupply,
                        HasFeedTrough = hasFeedTrough,
                        HasWaterTrough = hasWaterTrough,
                        HasMilkingStation = hasMilking,
                        HasButcheryStation = hasButchery,
                        HasAdjacentStorage = hasAdjacentStorage,
                        HasDirectUpstreamBelt = directUp,
                        HasDirectDownstreamBelt = directDown,
                        HasPipeSupport = pipeSup,
                        HasUpstreamOrClusterProducer = directUp || nonStorageProducerCount >= 2 || clusterHasConveyor
                    };

                    ApplyNearbyAuxiliaryStationChecks(
                        node,
                        poses,
                        stationById: null,
                        config: config,
                        ref f.HasMilkingStation,
                        ref f.HasButcheryStation,
                        ref f.HasUpstreamOrClusterProducer);

                    results[id] = f;
                }
            }
        }

        public static bool EvaluateRequirementFlags(AgriRequirementKind kind, in StationConnectionFlags flags)
        {
            return kind switch
            {
                AgriRequirementKind.WaterSupply => flags.HasWaterSupply,
                AgriRequirementKind.NutrientSupply => flags.HasNutrientSupply,
                AgriRequirementKind.WaterTrough => flags.HasWaterTrough,
                AgriRequirementKind.FeedTrough => flags.HasFeedTrough,
                AgriRequirementKind.MilkingStation => flags.HasMilkingStation,
                AgriRequirementKind.ButcheryStation => flags.HasButcheryStation,
                AgriRequirementKind.WasherWaterOrUpstream => flags.HasWaterSupply || flags.HasUpstreamOrClusterProducer,
                AgriRequirementKind.ProcessingLineConnection =>
                    flags.HasDirectUpstreamBelt ||
                    flags.HasDirectDownstreamBelt ||
                    flags.HasPipeSupport ||
                    flags.HasAdjacentStorage ||
                    flags.HasUpstreamOrClusterProducer,
                AgriRequirementKind.CompostConnection =>
                    flags.HasUpstreamOrClusterProducer ||
                    flags.HasAdjacentStorage ||
                    flags.HasWaterSupply ||
                    flags.HasFeedTrough,
                _ => true
            };
        }

        private static void BuildSpatialLinks(
            List<NodePose> poses,
            out Dictionary<string, NodePose> directNext,
            out List<int>[] adj,
            out List<NodePose> outputSinks,
            out Dictionary<string, string> upstreamStationById,
            out Dictionary<string, string> downstreamStationById)
        {
            int n = poses.Count;
            directNext = new Dictionary<string, NodePose>(n, StringComparer.OrdinalIgnoreCase);
            var usedInputs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var src in poses)
            {
                if (!src.HasBeltOut || src.IsOutputSink)
                    continue;

                NodePose? bestDst = null;
                double bestDistSq = MaxBeltPortGapMeters * MaxBeltPortGapMeters;

                foreach (var dst in poses)
                {
                    if (ReferenceEquals(src, dst) || !dst.HasBeltIn || dst.IsOutputSink)
                        continue;
                    if (usedInputs.Contains(dst.Snapshot.InstanceId))
                        continue;

                    // Prevent opposing 180-degree head-on collisions from linking backwards; allow straight (1.0) and 90-deg turns (0.0)
                    double alignDot = src.RightX * dst.RightX + src.RightZ * dst.RightZ;
                    if (alignDot < -0.25)
                        continue;

                    double dx = src.OutX - dst.InX;
                    double dz = src.OutZ - dst.InZ;
                    double dSq = dx * dx + dz * dz;
                    if (dSq <= bestDistSq)
                    {
                        bestDistSq = dSq;
                        bestDst = dst;
                    }
                }

                if (bestDst != null)
                {
                    directNext[src.Snapshot.InstanceId] = bestDst;
                    usedInputs.Add(bestDst.Snapshot.InstanceId);
                }
            }

            upstreamStationById = new Dictionary<string, string>(n, StringComparer.OrdinalIgnoreCase);
            downstreamStationById = new Dictionary<string, string>(n, StringComparer.OrdinalIgnoreCase);

            foreach (var src in poses)
            {
                if (src.IsConveyor || src.IsOutputSink)
                    continue;

                NodePose? cursor = directNext.TryGetValue(src.Snapshot.InstanceId, out var first) ? first : null;
                int hops = 0;
                while (cursor != null && cursor.IsConveyor && hops < MaxConveyorBridgeHops)
                {
                    cursor = directNext.TryGetValue(cursor.Snapshot.InstanceId, out var nxt) ? nxt : null;
                    hops++;
                }

                if (cursor != null && !cursor.IsConveyor && !cursor.IsOutputSink &&
                    !upstreamStationById.ContainsKey(cursor.Snapshot.InstanceId) &&
                    !string.Equals(src.Snapshot.InstanceId, cursor.Snapshot.InstanceId, StringComparison.OrdinalIgnoreCase))
                {
                    downstreamStationById[src.Snapshot.InstanceId] = cursor.Snapshot.InstanceId;
                    upstreamStationById[cursor.Snapshot.InstanceId] = src.Snapshot.InstanceId;
                }
            }

            adj = new List<int>[n];
            for (int i = 0; i < n; i++)
                adj[i] = new List<int>(4);

            var indexById = new Dictionary<string, int>(n, StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < n; i++)
                indexById[poses[i].Snapshot.InstanceId] = i;

            foreach (var kv in directNext)
            {
                if (indexById.TryGetValue(kv.Key, out int u) &&
                    indexById.TryGetValue(kv.Value.Snapshot.InstanceId, out int v) &&
                    !poses[u].IsOutputSink && !poses[v].IsOutputSink)
                {
                    if (!adj[u].Contains(v)) adj[u].Add(v);
                    if (!adj[v].Contains(u)) adj[v].Add(u);
                }
            }

            for (int i = 0; i < n; i++)
            {
                if (poses[i].IsOutputSink)
                    continue;

                for (int j = i + 1; j < n; j++)
                {
                    if (poses[j].IsOutputSink)
                        continue;

                    if (ComputeEdgeGap(poses[i], poses[j]) <= MaxPhysicalTouchGapMeters)
                    {
                        if (!adj[i].Contains(j)) adj[i].Add(j);
                        if (!adj[j].Contains(i)) adj[j].Add(i);
                    }
                }
            }

            outputSinks = new List<NodePose>(8);
            for (int i = 0; i < n; i++)
            {
                if (poses[i].IsOutputSink)
                    outputSinks.Add(poses[i]);
            }
        }

        private static int CountPipeSupportsForNode(NodePose target, List<NodePose> poses)
        {
            if (!target.HasPipeIn)
                return 0;

            int count = 0;
            foreach (var prov in poses)
            {
                if (!prov.HasPipeOut ||
                    string.Equals(prov.Snapshot.InstanceId, target.Snapshot.InstanceId, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                double dx = prov.Snapshot.PositionX - target.Snapshot.PositionX;
                double dz = prov.Snapshot.PositionZ - target.Snapshot.PositionZ;
                double centerDistSq = dx * dx + dz * dz;

                double portDx = prov.OutX - target.InX;
                double portDz = prov.OutZ - target.InZ;
                double portDistSq = portDx * portDx + portDz * portDz;

                if (centerDistSq <= MaxPipeCoupleDistanceMeters * MaxPipeCoupleDistanceMeters ||
                    portDistSq <= 1.50 * 1.50 ||
                    ComputeEdgeGap(prov, target) <= MaxPhysicalTouchGapMeters)
                {
                    count++;
                }
            }

            return count;
        }

        private static List<int> CollectClusterBfs(int startIndex, List<NodePose> poses, List<int>[] adj)
        {
            var cluster = new List<int>();
            if (poses[startIndex].IsOutputSink)
                return cluster;

            var visited = new bool[poses.Count];
            var queue = new Queue<int>();
            visited[startIndex] = true;
            queue.Enqueue(startIndex);

            while (queue.Count > 0)
            {
                int cur = queue.Dequeue();
                cluster.Add(cur);
                foreach (int nxt in adj[cur])
                {
                    if (!visited[nxt])
                    {
                        visited[nxt] = true;
                        queue.Enqueue(nxt);
                    }
                }
            }

            return cluster;
        }

        private static void AggregateClusterFlags(
            List<int> cluster,
            List<NodePose> poses,
            List<NodePose> outputSinks,
            Dictionary<string, FarmStationState>? stationById,
            FarmConfigDatabase config,
            out bool hasWaterSupply,
            out bool hasNutrientSupply,
            out bool hasFeedTrough,
            out bool hasWaterTrough,
            out bool hasMilking,
            out bool hasButchery,
            out bool clusterTouchesStorage,
            out int nonStorageProducerCount)
        {
            hasWaterSupply = false;
            hasNutrientSupply = false;
            hasFeedTrough = false;
            hasWaterTrough = false;
            hasMilking = false;
            hasButchery = false;
            clusterTouchesStorage = false;
            nonStorageProducerCount = 0;

            foreach (int idx in cluster)
            {
                var node = poses[idx];
                string eq = node.Snapshot.EquipmentId;

                if (string.Equals(eq, "water_tank", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(eq, "irrigation_system", StringComparison.OrdinalIgnoreCase))
                {
                    hasWaterSupply = true;
                    hasWaterTrough = true;
                }
                else if (string.Equals(eq, "nutrient_tank", StringComparison.OrdinalIgnoreCase) ||
                         string.Equals(eq, "fertilizer_mixer", StringComparison.OrdinalIgnoreCase) ||
                         string.Equals(eq, "compost_bin", StringComparison.OrdinalIgnoreCase))
                {
                    hasNutrientSupply = true;
                }
                else if (string.Equals(eq, "feed_trough", StringComparison.OrdinalIgnoreCase))
                {
                    hasFeedTrough = true;
                }
                else if (string.Equals(eq, "water_trough", StringComparison.OrdinalIgnoreCase))
                {
                    hasWaterTrough = true;
                }
                else if (string.Equals(eq, "milking_machine", StringComparison.OrdinalIgnoreCase) ||
                         string.Equals(eq, "milk_tank", StringComparison.OrdinalIgnoreCase))
                {
                    hasMilking = true;
                }
                else if (string.Equals(eq, "butchery_station", StringComparison.OrdinalIgnoreCase))
                {
                    if (stationById == null ||
                        !stationById.TryGetValue(node.Snapshot.InstanceId, out var bState) ||
                        (bState.IsEnabled && bState.Condition > config.Balance.BreakdownConditionThreshold))
                    {
                        hasButchery = true;
                    }
                }

                if (!node.IsConveyor && !node.IsOutputSink && node.Snapshot.Kind != StationKind.Support)
                    nonStorageProducerCount++;

                if (!clusterTouchesStorage && outputSinks.Count > 0)
                {
                    foreach (var sink in outputSinks)
                    {
                        double dx = node.OutX - sink.Snapshot.PositionX;
                        double dz = node.OutZ - sink.Snapshot.PositionZ;
                        if (dx * dx + dz * dz <= MaxStorageDischargeDistanceMeters * MaxStorageDischargeDistanceMeters ||
                            ComputeEdgeGap(node, sink) <= MaxPhysicalTouchGapMeters)
                        {
                            clusterTouchesStorage = true;
                            break;
                        }
                    }
                }
            }
        }

        /// <summary>
        /// Allows auxiliary barn stations (Milking Machine / Milk Tank for dairy pens, Butchery Station
        /// for meat/pig pens) to be placed anywhere nearby within <see cref="MaxNearbyStationDistanceMeters"/>
        /// instead of requiring tight adjacency right against the pen border.
        /// Also allows a nearby Butchery Station to count an adjacent/nearby meat pen as its upstream source.
        /// </summary>
        private static void ApplyNearbyAuxiliaryStationChecks(
            NodePose targetNode,
            List<NodePose> poses,
            Dictionary<string, FarmStationState>? stationById,
            FarmConfigDatabase config,
            ref bool hasMilking,
            ref bool hasButchery,
            ref bool hasUpstreamOrClusterProducer)
        {
            string targetEq = targetNode.Snapshot.EquipmentId;
            bool isLivestockPen = targetNode.Snapshot.Kind == StationKind.LivestockPen;
            bool isButchery = string.Equals(targetEq, "butchery_station", StringComparison.OrdinalIgnoreCase);

            if (!isLivestockPen && !isButchery)
                return;

            for (int i = 0; i < poses.Count; i++)
            {
                var other = poses[i];
                if (ReferenceEquals(other, targetNode))
                    continue;

                if (ComputeEdgeGap(targetNode, other) > MaxNearbyStationDistanceMeters)
                    continue;

                string otherEq = other.Snapshot.EquipmentId;

                if (isLivestockPen)
                {
                    if (!hasMilking &&
                        (string.Equals(otherEq, "milking_machine", StringComparison.OrdinalIgnoreCase) ||
                         string.Equals(otherEq, "milk_tank", StringComparison.OrdinalIgnoreCase)))
                    {
                        hasMilking = true;
                    }
                    else if (!hasButchery &&
                             string.Equals(otherEq, "butchery_station", StringComparison.OrdinalIgnoreCase))
                    {
                        if (stationById == null ||
                            !stationById.TryGetValue(other.Snapshot.InstanceId, out var bState) ||
                            (bState.IsEnabled && bState.Condition > config.Balance.BreakdownConditionThreshold))
                        {
                            hasButchery = true;
                        }
                    }
                }
                else if (isButchery && !hasUpstreamOrClusterProducer &&
                         (string.Equals(otherEq, "livestock_pen", StringComparison.OrdinalIgnoreCase) ||
                          string.Equals(otherEq, "pig_pen", StringComparison.OrdinalIgnoreCase)))
                {
                    hasUpstreamOrClusterProducer = true;
                }
            }
        }

        public static void RebuildTopology(
            FarmFacilityData farm,
            IReadOnlyList<PlacedStationSnapshot> placed,
            FarmConfigDatabase config)
        {
            foreach (var st in farm.Stations)
            {
                st.LineId = string.Empty;
                st.LineStageIndex = 0;
                st.LineTotalStages = 0;
                st.UpstreamStationId = string.Empty;
                st.DownstreamStationId = string.Empty;
                st.ConnectedPipeSupportCount = 0;
                st.HasAdjacentOutputStorage = false;

                st.SpatialTopologyEvaluated = false;
                st.HasConnectedWaterSupply = false;
                st.HasConnectedNutrientSupply = false;
                st.HasConnectedFeedTrough = false;
                st.HasConnectedWaterTrough = false;
                st.HasConnectedMilkingStation = false;
                st.HasConnectedButcheryStation = false;
                st.HasConnectedUpstreamMachine = false;
                st.MissingConnectionsSummary = string.Empty;
            }
            farm.ActiveProductionLineCount = 0;

            if (placed == null || placed.Count == 0 || !placed.Any(p => p.HasWorldTransform))
                return;

            var poses = placed
                .Where(p => p.HasWorldTransform)
                .Select(p => new NodePose(p, config.GetEquipment(p.EquipmentId)))
                .ToList();

            var stationById = farm.Stations.ToDictionary(s => s.InstanceId, StringComparer.OrdinalIgnoreCase);

            foreach (var p in poses)
            {
                if (stationById.TryGetValue(p.Snapshot.InstanceId, out var st))
                    st.SpatialTopologyEvaluated = true;
            }

            // 1-2. Spatial belt & adjacency links
            BuildSpatialLinks(
                poses,
                out _,
                out var adj,
                out var outputSinks,
                out var upstreamById,
                out var downstreamById);

            foreach (var kv in downstreamById)
            {
                if (stationById.TryGetValue(kv.Key, out var srcSt))
                    srcSt.DownstreamStationId = kv.Value;
            }
            foreach (var kv in upstreamById)
            {
                if (stationById.TryGetValue(kv.Key, out var dstSt))
                    dstSt.UpstreamStationId = kv.Value;
            }

            // 3. Pipe coupling counts
            foreach (var target in poses)
            {
                if (target.HasPipeIn && stationById.TryGetValue(target.Snapshot.InstanceId, out var targetState))
                    targetState.ConnectedPipeSupportCount = CountPipeSupportsForNode(target, poses);
            }

            // 4-5. BFS per connected physical cluster to propagate utility & machine availability
            var clusterVisited = new bool[poses.Count];
            for (int start = 0; start < poses.Count; start++)
            {
                if (clusterVisited[start] || poses[start].IsOutputSink)
                    continue;

                var cluster = CollectClusterBfs(start, poses, adj);
                foreach (int idx in cluster)
                    clusterVisited[idx] = true;

                AggregateClusterFlags(
                    cluster,
                    poses,
                    outputSinks,
                    stationById,
                    config,
                    out bool hasWaterSupply,
                    out bool hasNutrientSupply,
                    out bool hasFeedTrough,
                    out bool hasWaterTrough,
                    out bool hasMilking,
                    out bool hasButchery,
                    out bool clusterTouchesStorage,
                    out int nonStorageProducerCount);

                foreach (int idx in cluster)
                {
                    var node = poses[idx];
                    if (!stationById.TryGetValue(node.Snapshot.InstanceId, out var st))
                        continue;

                    bool nodeMilking = hasMilking;
                    bool nodeButchery = hasButchery;
                    bool nodeUpstream = !string.IsNullOrEmpty(st.UpstreamStationId) ||
                                        nonStorageProducerCount >= 2 ||
                                        (cluster.Count >= 2 && cluster.Any(cIdx => poses[cIdx].IsConveyor));

                    ApplyNearbyAuxiliaryStationChecks(
                        node,
                        poses,
                        stationById,
                        config,
                        ref nodeMilking,
                        ref nodeButchery,
                        ref nodeUpstream);

                    st.HasConnectedWaterSupply = hasWaterSupply;
                    st.HasConnectedNutrientSupply = hasNutrientSupply;
                    st.HasConnectedFeedTrough = hasFeedTrough;
                    st.HasConnectedWaterTrough = hasWaterTrough;
                    st.HasConnectedMilkingStation = nodeMilking;
                    st.HasConnectedButcheryStation = nodeButchery;
                    st.HasConnectedUpstreamMachine = nodeUpstream;
                    if (clusterTouchesStorage)
                        st.HasAdjacentOutputStorage = true;
                }
            }

            // 6. Assign Line IDs ("L1", "L2", ...) and stage indices to connected chains
            int lineNum = 0;
            var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var st in farm.Stations)
            {
                if (!string.IsNullOrEmpty(st.UpstreamStationId))
                    continue;
                if (string.IsNullOrEmpty(st.DownstreamStationId))
                    continue;

                var chain = new List<FarmStationState>();
                FarmStationState? cur = st;
                while (cur != null && visited.Add(cur.InstanceId))
                {
                    chain.Add(cur);
                    cur = !string.IsNullOrEmpty(cur.DownstreamStationId) &&
                          stationById.TryGetValue(cur.DownstreamStationId, out var nxt)
                        ? nxt
                        : null;
                }

                if (chain.Count >= 2)
                {
                    lineNum++;
                    string lineId = $"L{lineNum}";
                    for (int i = 0; i < chain.Count; i++)
                    {
                        chain[i].LineId = lineId;
                        chain[i].LineStageIndex = i + 1;
                        chain[i].LineTotalStages = chain.Count;
                    }
                }
            }

            farm.ActiveProductionLineCount = lineNum;

            // 7. Populate MissingConnectionsSummary immediately for UI inspection
            foreach (var st in farm.Stations)
            {
                if (!st.SpatialTopologyEvaluated)
                    continue;

                if (st.Kind == StationKind.CropStation || st.Kind == StationKind.OrchardStation)
                {
                    ValidateCropStationConnections(st, true, out var missing);
                    st.MissingConnectionsSummary = missing;
                }
                else if (st.Kind == StationKind.LivestockPen)
                {
                    var animal = !string.IsNullOrWhiteSpace(st.AnimalTypeId) ? config.GetAnimal(st.AnimalTypeId) : null;
                    if (animal != null)
                    {
                        ValidateLivestockPenConnections(st, animal, true, out var missing);
                        st.MissingConnectionsSummary = missing;
                    }
                    else
                    {
                        var defaultMissing = new List<string>();
                        if (!st.HasConnectedWaterTrough) defaultMissing.Add("รางน้ำสัตว์");
                        if (!st.HasConnectedFeedTrough) defaultMissing.Add("รางอาหารสัตว์");
                        if (string.Equals(st.EquipmentId, "dairy_cow_pen", StringComparison.OrdinalIgnoreCase) && !st.HasConnectedMilkingStation)
                            defaultMissing.Add("เครื่องรีดนม / ถังเก็บนม");
                        else if ((string.Equals(st.EquipmentId, "pig_pen", StringComparison.OrdinalIgnoreCase) ||
                                  string.Equals(st.EquipmentId, "livestock_pen", StringComparison.OrdinalIgnoreCase)) &&
                                 !st.HasConnectedButcheryStation)
                            defaultMissing.Add("สถานีชำแหละ/ผลิตเนื้อ (หรือวางต่อสายพาน)");
                        st.MissingConnectionsSummary = string.Join(", ", defaultMissing);
                    }
                }
                else if (st.Kind == StationKind.ProcessingMachine)
                {
                    var recipe = !string.IsNullOrWhiteSpace(st.SelectedRecipeId) ? config.GetRecipe(st.SelectedRecipeId) : null;
                    ValidateProcessingMachineConnections(st, recipe, true, out var missing);
                    st.MissingConnectionsSummary = missing;
                }

                if (string.IsNullOrEmpty(st.MissingConnectionsSummary) && st.WorkState == StationWorkState.MissingConnection)
                {
                    st.WorkState = StationWorkState.Idle;
                    if (!string.IsNullOrEmpty(st.StatusNote) &&
                        (st.StatusNote.StartsWith("ขาดการเชื่อมต่อ", StringComparison.Ordinal) ||
                         st.StatusNote.StartsWith("Missing", StringComparison.OrdinalIgnoreCase)))
                    {
                        st.StatusNote = string.Empty;
                    }
                }
            }
        }

        public static bool ValidateCropStationConnections(
            FarmStationState station,
            bool requireConnectedLines,
            out string missingSummary)
        {
            missingSummary = string.Empty;
            if (!requireConnectedLines || !station.SpatialTopologyEvaluated)
                return true;

            var missing = new List<string>(2);
            if (!station.HasConnectedWaterSupply)
                missing.Add("แท้งก์น้ำ / ระบบน้ำ");
            if (!station.HasConnectedNutrientSupply)
                missing.Add("ถังปุ๋ย / สารอาหาร");

            if (missing.Count == 0)
                return true;

            missingSummary = string.Join(", ", missing);
            return false;
        }

        public static bool ValidateLivestockPenConnections(
            FarmStationState pen,
            AnimalDefinition animal,
            bool requireConnectedLines,
            out string missingSummary)
        {
            missingSummary = string.Empty;
            if (!requireConnectedLines || !pen.SpatialTopologyEvaluated)
                return true;

            var missing = new List<string>(4);
            if (!pen.HasConnectedWaterTrough)
                missing.Add("รางน้ำสัตว์");
            if (!pen.HasConnectedFeedTrough)
                missing.Add("รางอาหารสัตว์");

            if (string.Equals(animal.Category, "Dairy", StringComparison.OrdinalIgnoreCase) && !pen.HasConnectedMilkingStation)
                missing.Add("เครื่องรีดนม / ถังเก็บนม");

            if (animal.IsMeatAnimal && !pen.HasConnectedButcheryStation)
                missing.Add("สถานีชำแหละ/ผลิตเนื้อ");

            if (missing.Count == 0)
                return true;

            missingSummary = string.Join(", ", missing);
            return false;
        }

        public static bool ValidateProcessingMachineConnections(
            FarmStationState machine,
            RecipeDefinition? recipe,
            bool requireConnectedLines,
            out string missingSummary)
        {
            missingSummary = string.Empty;
            if (!requireConnectedLines || !machine.SpatialTopologyEvaluated)
                return true;

            if (string.Equals(machine.EquipmentId, "compost_bin", StringComparison.OrdinalIgnoreCase))
            {
                bool hasAnyCompostLink = machine.HasConnectedUpstreamMachine ||
                                         machine.HasAdjacentOutputStorage ||
                                         machine.HasConnectedWaterSupply ||
                                         machine.HasConnectedFeedTrough ||
                                         !string.IsNullOrEmpty(machine.UpstreamStationId) ||
                                         !string.IsNullOrEmpty(machine.DownstreamStationId);
                if (hasAnyCompostLink)
                    return true;

                missingSummary = "คอกสัตว์ / แปลงปลูก / ชั้นวางสินค้า Native";
                return false;
            }

            if ((string.Equals(machine.EquipmentId, "vegetable_washer", StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(machine.EquipmentId, "washing_sorting_station", StringComparison.OrdinalIgnoreCase)) &&
                !machine.HasConnectedWaterSupply &&
                !machine.HasConnectedUpstreamMachine)
            {
                missingSummary = "แท้งก์น้ำ หรือ แปลงปลูก/สายพานต้นทาง";
                return false;
            }

            if (recipe != null && recipe.Id.StartsWith("line_", StringComparison.OrdinalIgnoreCase))
            {
                if (string.IsNullOrEmpty(machine.UpstreamStationId))
                {
                    missingSummary = "เครื่องจักรต้นทาง / สายพานลำเลียง";
                    return false;
                }
                return true;
            }

            bool hasAnyLineLink = !string.IsNullOrEmpty(machine.UpstreamStationId) ||
                                  !string.IsNullOrEmpty(machine.DownstreamStationId) ||
                                  machine.ConnectedPipeSupportCount > 0 ||
                                  machine.HasAdjacentOutputStorage ||
                                  machine.HasConnectedUpstreamMachine;

            if (hasAnyLineLink)
                return true;

            missingSummary = "สายพาน / เครื่องจักรต้นทาง / ชั้นวางสินค้า Native";
            return false;
        }

        public static float GetLineSpeedMultiplier(FarmStationState station)
        {
            float bonus = 0f;
            if (!string.IsNullOrEmpty(station.UpstreamStationId))
                bonus += 0.15f;
            if (!string.IsNullOrEmpty(station.DownstreamStationId))
                bonus += 0.15f;
            if (station.ConnectedPipeSupportCount > 0)
                bonus += Math.Min(0.16f, station.ConnectedPipeSupportCount * 0.08f);
            if (station.HasAdjacentOutputStorage)
                bonus += 0.10f;

            return 1.0f + Math.Min(0.45f, bonus);
        }

        public static float GetLineQualityBonus(FarmStationState station)
        {
            float bonus = 0f;
            if (!string.IsNullOrEmpty(station.UpstreamStationId) || !string.IsNullOrEmpty(station.DownstreamStationId))
                bonus += 5f;
            if (station.ConnectedPipeSupportCount > 0)
                bonus += Math.Min(10f, station.ConnectedPipeSupportCount * 5f);
            if (station.HasAdjacentOutputStorage)
                bonus += 3f;
            return bonus;
        }

        /// <summary>
        /// Routes newly produced items directly into a connected downstream ProcessingMachine's inline conveyor buffer
        /// if that machine's recipe consumes <paramref name="itemId"/>; deposits any remaining units onto Native Storage Shelves.
        /// </summary>
        public static int DeliverOutputToLineOrStorage(
            FarmFacilityData farm,
            FarmStationState producer,
            IFarmWorldAdapter world,
            FarmConfigDatabase config,
            string itemId,
            int amount,
            float unitWholesalePrice)
        {
            if (amount <= 0 || string.IsNullOrWhiteSpace(itemId))
                return 0;

            int remaining = amount;
            int deliveredInline = 0;

            if (!string.IsNullOrEmpty(producer.DownstreamStationId))
            {
                var downstream = farm.Stations.FirstOrDefault(s =>
                    string.Equals(s.InstanceId, producer.DownstreamStationId, StringComparison.OrdinalIgnoreCase));

                if (downstream != null &&
                    downstream.IsEnabled &&
                    downstream.Kind == StationKind.ProcessingMachine &&
                    !string.IsNullOrWhiteSpace(downstream.SelectedRecipeId))
                {
                    var dsRecipe = config.GetRecipe(downstream.SelectedRecipeId);
                    bool usesItem = dsRecipe != null &&
                                    dsRecipe.Inputs.Any(ing => ing.MatchesItem(itemId));

                    if (usesItem)
                    {
                        // Flush incompatible leftover buffer to storage before accepting new item
                        if (downstream.InlineBufferCount > 0 &&
                            !string.Equals(downstream.InlineBufferItemId, itemId, StringComparison.OrdinalIgnoreCase))
                        {
                            FlushInlineBufferToStorage(farm, downstream, world);
                        }

                        if (downstream.InlineBufferCount == 0 ||
                            string.Equals(downstream.InlineBufferItemId, itemId, StringComparison.OrdinalIgnoreCase))
                        {
                            int space = Math.Max(0, MaxInlineBufferCapacity - downstream.InlineBufferCount);
                            int handoff = Math.Min(remaining, space);
                            if (handoff > 0)
                            {
                                downstream.InlineBufferItemId = itemId;
                                downstream.InlineBufferCount += handoff;
                                remaining -= handoff;
                                deliveredInline += handoff;
                            }
                        }
                    }
                }
            }

            int depositedToStorage = remaining > 0
                ? world.TryDepositPhysicalItemStock(farm.AddressKey, itemId, remaining, unitWholesalePrice)
                : 0;

            return deliveredInline + depositedToStorage;
        }

        public static void FlushInlineBufferToStorage(
            FarmFacilityData farm,
            FarmStationState station,
            IFarmWorldAdapter world)
        {
            if (station.InlineBufferCount <= 0 || string.IsNullOrWhiteSpace(station.InlineBufferItemId))
                return;

            int moved = world.TryDepositPhysicalItemStock(
                farm.AddressKey,
                station.InlineBufferItemId,
                station.InlineBufferCount,
                6f);

            station.InlineBufferCount = Math.Max(0, station.InlineBufferCount - moved);
            if (station.InlineBufferCount == 0)
                station.InlineBufferItemId = string.Empty;
        }

        /// <summary>
        /// Atomically consumes all recipe ingredients using the station's inline conveyor buffer first,
        /// then pulling remaining quantities from Native Storage Shelves. Zero partial consumption if any input is short.
        /// </summary>
        public static bool TryConsumeRecipeInputsWithInlineBufferAtomic(
            FarmFacilityData farm,
            FarmStationState machine,
            RecipeDefinition recipe,
            IFarmWorldAdapter world)
        {
            if (recipe.Inputs == null || recipe.Inputs.Count == 0)
                return true;

            int inlineAvail = machine.InlineBufferCount;
            string inlineId = machine.InlineBufferItemId;

            // Phase 1: Verify full availability across inline buffer + physical storage shelves
            // (supports alternativeItemIds so generic fruit/vegetable recipes accept any valid produce)
            var storageNeeded = new List<RecipeIngredient>(recipe.Inputs.Count);
            var plannedStorageByItem = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            int inlineToUse = 0;

            foreach (var ing in recipe.Inputs)
            {
                int useFromInline = 0;
                if (inlineAvail > 0 && ing.MatchesItem(inlineId))
                {
                    useFromInline = Math.Min(ing.Quantity, inlineAvail - inlineToUse);
                    inlineToUse += useFromInline;
                }

                int needFromShelf = ing.Quantity - useFromInline;
                if (needFromShelf > 0)
                {
                    int remainingNeed = needFromShelf;
                    foreach (var candId in ing.GetAllAcceptedItemIds())
                    {
                        if (remainingNeed <= 0) break;
                        int totalInShelf = world.GetPhysicalItemStock(farm.AddressKey, candId);
                        int alreadyPlanned = plannedStorageByItem.TryGetValue(candId, out var p) ? p : 0;
                        int available = Math.Max(0, totalInShelf - alreadyPlanned);
                        if (available <= 0) continue;

                        int take = Math.Min(remainingNeed, available);
                        plannedStorageByItem[candId] = alreadyPlanned + take;
                        storageNeeded.Add(new RecipeIngredient { ItemId = candId, Quantity = take });
                        remainingNeed -= take;
                    }

                    if (remainingNeed > 0)
                        return false;
                }
            }

            // Phase 2: Consume shelf portion atomically first
            if (storageNeeded.Count > 0 && !world.TryConsumeAllPhysicalInputsAtomic(farm.AddressKey, storageNeeded))
                return false;

            // Phase 3: Deduct inline conveyor buffer
            if (inlineToUse > 0)
            {
                machine.InlineBufferCount = Math.Max(0, machine.InlineBufferCount - inlineToUse);
                if (machine.InlineBufferCount == 0)
                    machine.InlineBufferItemId = string.Empty;
            }

            return true;
        }

        private static bool IsPipeProvider(string eqId)
        {
            return eqId switch
            {
                "water_tank" => true,
                "nutrient_tank" => true,
                "fertilizer_mixer" => true,
                "irrigation_system" => true,
                "milking_machine" => true,
                "milk_tank" => true,
                "feed_trough" => true,
                "water_trough" => true,
                "chicken_pen" => true,
                "dairy_cow_pen" => true,
                "livestock_pen" => true,
                "pig_pen" => true,
                _ => false
            };
        }

        private static double EstimateDefaultWidth(string eqId)
        {
            return eqId switch
            {
                "conveyor_belt" => 2.0,
                "washing_sorting_station" => 2.4,
                "bottle_filler" => 2.4,
                "bagging_machine" => 2.2,
                "vegetable_washer" => 2.0,
                "packaging_machine" => 1.8,
                "butchery_station" => 2.0,
                "pasteurizer_machine" => 1.8,
                "cheese_vat" => 1.65,
                "yogurt_tank" => 1.25,
                "juicer_machine" => 1.45,
                "hydroponic_rack" => 2.0,
                "vertical_rack" => 1.8,
                "dwc_table" => 2.0,
                "seedling_table" => 1.8,
                "dairy_cow_pen" => 2.7,
                "livestock_pen" => 2.7,
                "pig_pen" => 2.5,
                "chicken_pen" => 2.4,
                "milking_machine" => 2.2,
                "feed_trough" => 1.55,
                "water_trough" => 1.4,
                _ => 1.5
            };
        }

        private static double EstimateDefaultDepth(string eqId)
        {
            return eqId switch
            {
                "dairy_cow_pen" => 1.85,
                "livestock_pen" => 1.75,
                "pig_pen" => 1.85,
                "chicken_pen" => 1.65,
                "milking_machine" => 1.15,
                "feed_trough" => 0.55,
                "water_trough" => 0.58,
                "conveyor_belt" => 0.78,
                _ => 1.0
            };
        }
    }
}
