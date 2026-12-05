using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace MultiplayerARPG
{
    [AutoStaticsCleanup]
    public partial class MapMarkerManager
    {
        private static readonly Dictionary<string, IMapMarker> s_allMarkers = new Dictionary<string, IMapMarker>();
        public static IReadOnlyDictionary<string, IMapMarker> AllMarkers => s_allMarkers;
        private static bool s_markersUpdated = false;
        private static readonly List<IMapMarker> s_markerValues = new List<IMapMarker>();
        public static List<IMapMarker> MarkerValues
        {
            get
            {
                if (s_markersUpdated)
                {
                    s_markersUpdated = false;
                    s_markerValues.Clear();
                    s_markerValues.AddRange(s_allMarkers.Values);
                }
                return s_markerValues;
            }
        }
        public static event System.Action<IMapMarker> OnAdded;
        public static event System.Action<IMapMarker> OnRemoved;

        [RuntimeInitializeOnLoadMethod]
        public static void Initialize()
        {
            s_allMarkers.Clear();
            s_markersUpdated = false;
            s_markerValues.Clear();
            OnAdded = null;
            OnRemoved = null;
        }

        public static void AddMarker(IMapMarker mapMarker)
        {
            if (!s_allMarkers.ContainsKey(mapMarker.MapMarkerId))
            {
                s_allMarkers.Add(mapMarker.MapMarkerId, mapMarker);
                s_markersUpdated = true;
                OnAdded?.Invoke(mapMarker);
            }
        }

        public static void RemoveMarker(IMapMarker mapMarker)
        {
            if (s_allMarkers.Remove(mapMarker.MapMarkerId))
            {
                s_markersUpdated = true;
                OnRemoved?.Invoke(mapMarker);
            }
        }
    }
}
