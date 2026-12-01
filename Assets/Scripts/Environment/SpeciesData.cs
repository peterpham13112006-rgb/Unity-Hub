using System.Collections.Generic;
using UnityEngine;

namespace IslandSurvival.Environment
{
    public enum Habitat { Water, Land, Shore, Air }
    public enum SpeciesKind { Rabbit, WildBoar, BeachCrab, CoastalSeagull, TropicalFish, Shark, Dolphin, Turtle, Ray, Jellyfish, Butterfly, Firefly }

    [CreateAssetMenu(menuName = "Island Survival/Wildlife Species", fileName = "Species")]
    public sealed class SpeciesData : ScriptableObject
    {
        public SpeciesKind kind;
        public Habitat habitat = Habitat.Land;
        [Min(.05f)] public float speed = 1.6f;
        [Min(.05f)] public float fleeSpeed = 4.8f;
        [Min(.1f)] public float turnSpeed = 8f;
        [Min(.05f)] public float minimumDepth = .5f;
        [Min(.05f)] public float swimDepth = .8f;
        [Min(.05f)] public float bodyRadius = .22f;
        [Min(.02f)] public float halfHeight = .12f;
        [Min(0)] public float fleeDistance = 5f;
        [Min(.5f)] public float shoreWidth = 9f;
        [Min(.1f)] public float shoreElevation = 3f;
        [Min(1)] public float flightHeight = 22f;
        [Min(1)] public int maximumPopulation = 66;
        [Min(15)] public float viewDistance = 95f;
        public bool oceanOnly;
        public bool canBreach;
        private static readonly Dictionary<SpeciesKind, SpeciesData> Defaults = new Dictionary<SpeciesKind, SpeciesData>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetCache() { Defaults.Clear(); }

        public static SpeciesData Get(SpeciesKind kind)
        {
            if (Defaults.TryGetValue(kind, out var found) && found != null) return found;
            var data = Resources.Load<SpeciesData>("Wildlife/Species/" + kind);
            if (data == null)
            {
                data = CreateInstance<SpeciesData>();
                data.hideFlags = HideFlags.HideAndDontSave;
                data.kind = kind;
                SetDefaults(data);
            }
            Defaults[kind] = data;
            return data;
        }

        public static void SetDefaults(SpeciesData data)
        {
            switch (data.kind)
            {
                case SpeciesKind.Rabbit: data.habitat=Habitat.Land; data.speed=1.6f; data.fleeSpeed=4.8f; data.maximumPopulation=8; break;
                case SpeciesKind.WildBoar: data.habitat=Habitat.Land; data.speed=1.3f; data.fleeSpeed=4.5f; data.bodyRadius=.45f; data.halfHeight=.4f; data.maximumPopulation=5; break;
                case SpeciesKind.BeachCrab: data.habitat=Habitat.Shore; data.speed=.65f; data.fleeSpeed=1.7f; data.fleeDistance=3.5f; data.halfHeight=.08f; data.maximumPopulation=12; break;
                case SpeciesKind.CoastalSeagull: data.habitat=Habitat.Air; data.speed=3.5f; data.fleeSpeed=5.5f; data.maximumPopulation=8; break;
                case SpeciesKind.TropicalFish: data.habitat=Habitat.Water; data.speed=1.3f; data.fleeSpeed=2.3f; data.minimumDepth=.65f; data.bodyRadius=.4f; data.fleeDistance=3.5f; break;
                case SpeciesKind.Shark: data.habitat=Habitat.Water; data.speed=2.4f; data.fleeSpeed=3.3f; data.minimumDepth=4.5f; data.swimDepth=1.2f; data.bodyRadius=2.1f; data.halfHeight=.55f; data.maximumPopulation=2; data.oceanOnly=true; break;
                case SpeciesKind.Dolphin: data.habitat=Habitat.Water; data.speed=3.2f; data.fleeSpeed=4f; data.minimumDepth=3.5f; data.swimDepth=.85f; data.bodyRadius=1.95f; data.halfHeight=.45f; data.maximumPopulation=3; data.canBreach=true; data.oceanOnly=true; break;
                case SpeciesKind.Turtle: data.habitat=Habitat.Water; data.speed=.75f; data.fleeSpeed=1.15f; data.minimumDepth=1.5f; data.swimDepth=.65f; data.bodyRadius=1f; data.halfHeight=.25f; data.maximumPopulation=3; data.oceanOnly=true; break;
                case SpeciesKind.Ray: data.habitat=Habitat.Water; data.speed=1.1f; data.fleeSpeed=1.8f; data.minimumDepth=1.8f; data.swimDepth=1.4f; data.bodyRadius=2.05f; data.halfHeight=.12f; data.maximumPopulation=2; data.oceanOnly=true; break;
                case SpeciesKind.Jellyfish: data.habitat=Habitat.Water; data.speed=.28f; data.fleeSpeed=.4f; data.minimumDepth=1.8f; data.swimDepth=1.05f; data.halfHeight=.95f; data.maximumPopulation=5; data.oceanOnly=true; break;
                case SpeciesKind.Butterfly: data.habitat=Habitat.Air; data.speed=.6f; data.fleeSpeed=1.1f; data.flightHeight=1.5f; data.maximumPopulation=12; break;
                case SpeciesKind.Firefly: data.habitat=Habitat.Air; data.speed=.2f; data.fleeSpeed=.4f; data.flightHeight=1.2f; data.maximumPopulation=20; break;
            }
        }
    }
}
