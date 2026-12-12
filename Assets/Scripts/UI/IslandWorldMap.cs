using System;
using System.Collections.Generic;
using FloatingIslandDefense;
using FloatingIslandDefense.Residents;
using UnityEngine;

namespace IslandLife.UI
{
    // Dùng chính texture và tọa độ minimap; không thêm camera hoặc dịch vụ bản đồ.
    [DefaultExecutionOrder(-600), DisallowMultipleComponent]
    public sealed partial class IslandWorldMap : MonoBehaviour
    {
        public enum MapLayer { Places, Residents, Docks, Quest }
        public IssumMinimap source;
        public FirstDay day;
        public QuestLiquidGlass glass;
        public KeyCode toggleKey = KeyCode.Tab;
        public float waterLevel = 5.05f;
        [NonSerialized] public Func<bool> CanOpen;

        public static IslandWorldMap Active { get; private set; }
        private static int blockedFrame = -1;
        public static bool IsOpen => Active != null && Active.open;
        public static bool BlocksGameplayInput => IsOpen || blockedFrame == Time.frameCount;
        public bool HasWaypoint { get; private set; }
        public Vector3 Waypoint { get; private set; }
        public Vector3? SelectedPoint => HasWaypoint ? Waypoint : (Vector3?)null;
        public string SelectedName { get; private set; } = "Chưa chọn điểm đến";
        public int MarkerCount => markers.Count;
        public int VisibleMarkerCount { get; private set; }
        public float Zoom => zoom;
        public Vector2 ViewCenter => centerUV;
        public Rect MapViewport => mapRect;
        public int OpenCount { get; private set; }

        private sealed class Marker
        {
            public Vector3 world;
            public string label;
            public MapLayer layer;
            public int icon;
        }
        private readonly List<Marker> markers = new List<Marker>();
        private readonly bool[] layers = { true, false, true, true };
        private IssumResident[] residents;
        private MeshCollider[] floors;
        private readonly HashSet<MeshCollider> registeredGround = new HashSet<MeshCollider>();
        private Transform cabin;
        private bool open, altPointer, panning;
        private float oldScale, zoom = 1, nextRefresh;
        private CursorLockMode oldLock, altLock;
        private bool oldVisible, altVisible;
        private Vector2 centerUV = Vector2.one * .5f;
        private Rect mapRect;
        private string hoveredName;
        private GUIStyle body, heading, title, centered, small;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic() { Active = null; blockedFrame = -1; }
        private void Awake()
        {
            if (Active != null && Active != this) { enabled = false; return; }
            Active = this;
            Resolve();
        }
        private void OnEnable() { if (Active == null) Active = this; }
        private void Resolve()
        {
            if (source == null) source = FindAnyObjectByType<IssumMinimap>();
            if (day == null) day = FindAnyObjectByType<FirstDay>();
            if (glass == null) glass = FindAnyObjectByType<QuestLiquidGlass>();
        }
        private bool Allowed()
        {
            Resolve();
            bool gameAllows = CanOpen != null ? CanOpen() : Time.timeScale > 0 && (Cursor.lockState == CursorLockMode.Locked || altPointer);
            return source != null && source.island != null && source.player != null && source.mapWidth > 0 &&
                  !CoastalFieldNotes.BlocksGameplayInput && !IslandPlayModes.MenuOpen && gameAllows;
        }
        public bool Open()
        {
            if (open) return true;
            if (Active != this || !Allowed()) return false;
            oldScale = Time.timeScale;
            oldLock = altPointer ? altLock : Cursor.lockState;
            oldVisible = altPointer ? altVisible : Cursor.visible;
            altPointer = false;
            open = true;
            panning = false;
            blockedFrame = Time.frameCount;
            OpenCount++;
            Time.timeScale = 0;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            residents = FindObjectsByType<IssumResident>();
            floors = FindObjectsByType<MeshCollider>();
            registeredGround.Clear();
            var expansion = FindAnyObjectByType<IslandArchipelagoExpansion>();
            if (expansion != null && expansion.districts != null)
                foreach (var district in expansion.districts)
                    if (district != null && district.terrain != null) registeredGround.Add(district.terrain);
            cabin = GameObject.Find("Nhà Gỗ Vọng Triều")?.transform;
            RefreshMarkers();
            return true;
        }
        public void Close()
        {
            if (!open) return;
            open = false;
            panning = false;
            blockedFrame = Time.frameCount;
            Time.timeScale = oldScale;
            Cursor.lockState = oldLock;
            Cursor.visible = oldVisible;
        }
        public void Toggle() { if (open) Close(); else Open(); }
        private void RestoreAlt()
        {
            if (!altPointer) return;
            altPointer = false;
            Cursor.lockState = altLock;
            Cursor.visible = altVisible;
        }
        private void OnDisable()
        {
            Close();
            RestoreAlt();
            if (Active == this) Active = null;
        }
        private void Update()
        {
            if (Active != this || CoastalFieldNotes.BlocksGameplayInput || IslandLife.IslandResidentSocial.BlocksGameplayInput) return;
            UpdateRoute();
            if (open)
            {
                // Đóng bản đồ trước khi xử lý bộ luật, không để hai menu giữ trạng thái pause cùng lúc.
                if (Input.GetKeyDown(KeyCode.F6)) { Close(); return; }
                if (Input.GetKeyDown(toggleKey) || Input.GetKeyDown(KeyCode.Escape)) { Close(); return; }
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                if (Time.unscaledTime >= nextRefresh) RefreshMarkers();
                return;
            }
            if (Input.GetKeyDown(toggleKey) && Allowed()) { Open(); return; }
            // FPS khóa chuột: giữ Alt để trỏ và bấm minimap, thả Alt sẽ trả lại trạng thái cũ.
            if (Input.GetKey(KeyCode.LeftAlt) && !altPointer && Allowed())
            {
                altLock = Cursor.lockState;
                altVisible = Cursor.visible;
                altPointer = true;
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            else if (altPointer && !Input.GetKey(KeyCode.LeftAlt)) RestoreAlt();
        }

        private Vector3 PlayerOnMap
        {
            get
            {
                var room = IssumRoomEntrance.Active;
                return room != null && room.islandReturn != null ? room.islandReturn.position : source.player.position;
            }
        }
        public void SetFilter(MapLayer layer, bool show) { layers[(int)layer] = show; }
        public bool GetFilter(MapLayer layer) => layers[(int)layer];
        public int MarkerCountForLayer(MapLayer layer) { int count = 0; foreach (var marker in markers) if (marker.layer == layer) count++; return count; }
        public void SetZoom(float value) { zoom = Mathf.Clamp(value, 1, 4); ClampView(); }
        public void CenterOnPlayer()
        {
            if (source == null || source.player == null) return;
            zoom = Mathf.Max(2, zoom);
            centerUV = source.PositionFor(PlayerOnMap);
            ClampView();
        }
        public void ResetView() { zoom = 1; centerUV = Vector2.one * .5f; }
        private void ClampView()
        {
            float half = .5f / zoom;
            centerUV.x = Mathf.Clamp(centerUV.x, half, 1 - half);
            centerUV.y = Mathf.Clamp(centerUV.y, half, 1 - half);
        }
        public Vector2 ScreenForWorld(Vector3 world) => mapRect.center + (source.PositionFor(world) - centerUV) * (mapRect.width * zoom);
        public bool TryMapPoint(Vector2 screen, out Vector3 world)
        {
            world = default;
            if (source == null || source.mapWidth <= 0 || mapRect.width <= 0 || !mapRect.Contains(screen)) return false;
            var uv = centerUV + (screen - mapRect.center) / (mapRect.width * zoom);
            if (uv.x < 0 || uv.x > 1 || uv.y < 0 || uv.y > 1) return false;
            world = new Vector3((uv.x - .5f) * source.mapWidth + source.mapCenter.x, waterLevel,
                (.5f - uv.y) * source.mapWidth + source.mapCenter.y);
            // Đánh dấu được cả biển; nếu là đất, lấy đúng cao độ collider nền, không lấy mái nhà.
            if (floors != null)
                foreach (var floor in floors)
                    if (floor != null && floor.enabled && floor.sharedMesh != null &&
                        (registeredGround.Contains(floor) || floor.sharedMesh.name == "BenDongCoast" || floor.sharedMesh.name.StartsWith("Coastline ", StringComparison.Ordinal) || floor.sharedMesh.name.StartsWith("Coast_", StringComparison.Ordinal) ||
                         floor.sharedMesh.name.StartsWith("mff_island_", StringComparison.Ordinal) || floor.name == "Issum • Đảo chính" || floor.name == "Đảo Rừng" ||
                         floor.name == "Đảo Mỏ" || floor.name == "Đảo Đồng Cỏ" || floor.name == "Đảo Bí Ẩn") &&
                        floor.Raycast(new Ray(new Vector3(world.x, 70, world.z), Vector3.down), out var hit, 90) && hit.point.y > world.y)
                        world.y = hit.point.y;
            return true;
        }
        public void SetWaypoint(Vector3 world, string label = null)
        {
            if (float.IsNaN(world.x) || float.IsInfinity(world.x) || float.IsNaN(world.y) || float.IsInfinity(world.y) || float.IsNaN(world.z) || float.IsInfinity(world.z)) return;
            Waypoint = world;
            HasWaypoint = true;
            routeDirty = true;
            SelectedName = string.IsNullOrEmpty(label) ? "Điểm đến đã đánh dấu" : label;
        }
        public void ClearWaypoint() { HasWaypoint = false; routeLegs.Clear(); routeDirty=true; SelectedName = "Chưa chọn điểm đến"; }

        public void RefreshMarkers()
        {
            markers.Clear();
            if (source == null) return;
            if (source.points != null)
                for (int i = 0; i < source.points.Length; i++)
                {
                    var p = source.points[i];
                    if (p.kind == "Dock") continue;
                    string name = p.kind == "Home" ? "Nhà" : p.kind == "Market" ? "Chợ" : p.kind == "Work" ? "Nơi làm việc" : "Địa điểm";
                    markers.Add(new Marker { world = p.world, label = name + " " + (i + 1), layer = MapLayer.Places,
                        icon = p.kind == "Home" ? 1 : p.kind == "Market" ? 2 : p.kind == "Work" ? 3 : 4 });
                }
            if (residents == null) residents = FindObjectsByType<IssumResident>();
            foreach (var resident in residents)
                if (resident != null && resident.gameObject.activeInHierarchy)
                    markers.Add(new Marker { world = resident.transform.position,
                        label = string.IsNullOrEmpty(resident.displayName) ? resident.name : resident.displayName,
                        layer = MapLayer.Residents, icon = -1 });
            if (day != null && day.notes != null && day.notes.landingPoints != null)
                for (int i = 0; i < day.notes.landingPoints.Length; i++)
                {
                    var dock = day.notes.landingPoints[i];
                    if (dock == null) continue;
                    string name = day.notes.destinations != null && i < day.notes.destinations.Length ? day.notes.destinations[i] : "Bến " + (i + 1);
                    markers.Add(new Marker { world = dock.position, label = name, layer = MapLayer.Docks, icon = 4 });
                }
            if (day != null && day.Objective != null)
                markers.Add(new Marker { world = day.Objective.position, label = "Nhiệm vụ hiện tại", layer = MapLayer.Quest, icon = 4 });
            var journey = day != null ? day.GetComponent<IslandLife.IslandRegionalJourney>() : null;
            if(journey!=null)for(int i=0;i<journey.regions.Length;i++) {
                var region=journey.regions[i];
                markers.Add(new Marker { world=region.camp.position, label=region.name+" · "+region.mission, layer=MapLayer.Quest, icon=4 });
                var target=journey.ObjectiveFor(i);
                if(target!=null&&target!=region.camp)markers.Add(new Marker { world=target.position, label=region.name+" · "+target.name, layer=MapLayer.Quest, icon=4 });
            }
            var contracts=day!=null?day.GetComponent<IslandLife.IslandExpeditionContracts>():null;
            if(contracts!=null){
                foreach(var region in contracts.regions)markers.Add(new Marker {world=region.basePoint.position,label=region.name+" · Hợp đồng mới",layer=MapLayer.Quest,icon=4});
                if(contracts.Objective!=null)markers.Add(new Marker {world=contracts.Objective.position,label=contracts.Active!=null?contracts.Active.title:"Căn cứ công trình",layer=MapLayer.Quest,icon=4});
            }
            var settlement = FindAnyObjectByType<IslandSettlementRevision>();
            if (settlement != null) foreach (var district in settlement.districts)
            {
                if (district.landmark != null)
                {
                    var entry = district.landmark.Find("ServicePoint");
                    markers.Add(new Marker { world = entry != null ? entry.position : district.landmark.position,
                        label = district.landmark.name, layer = MapLayer.Places, icon = 3 });
                }
                if (zoom > 1.8f) foreach (var home in district.homes)
                {
                    var entry = home.Find("DoorOutside");
                    if (entry != null) markers.Add(new Marker { world = entry.position, label = home.name, layer = MapLayer.Places, icon = 1 });
                }
            }
            nextRefresh = Time.unscaledTime + .35f;
        }

        private void Styles(float scale)
        {
            if (body == null)
            {
                body = new GUIStyle(GUI.skin.label) { wordWrap = true, richText = false };
                heading = new GUIStyle(body) { fontStyle = FontStyle.Bold };
                title = new GUIStyle(heading);
                centered = new GUIStyle(body) { alignment = TextAnchor.MiddleCenter, wordWrap = false };
                small = new GUIStyle(body);
            }
            body.fontSize = Mathf.Max(14, Mathf.RoundToInt(15 * scale));
            heading.fontSize = Mathf.Max(16, Mathf.RoundToInt(16 * scale));
            title.fontSize = Mathf.RoundToInt(23 * scale);
            centered.fontSize = Mathf.RoundToInt(14 * scale);
            small.fontSize = Mathf.Max(12, Mathf.RoundToInt(12 * scale));
            foreach (var style in new[] { body, heading, title, centered, small }) style.normal.textColor = new Color(.96f, .97f, .94f);
        }
        private static void Fill(Rect rect, Color color, float radius = 0)
        {
            GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, color, 0, radius);
        }
        private bool Button(Rect rect, string label, bool selected, float scale)
        {
            bool clicked = Chrome.Button(rect, label, Mathf.Max(14, Mathf.RoundToInt(14 * scale)));
            if (selected) Fill(new Rect(rect.x, rect.y + 5 * scale, 3 * scale, rect.height - 10 * scale), new Color(.91f, .74f, .39f), 2 * scale);
            return clicked;
        }
        private IslandLiquidChrome Chrome => IslandLiquidChrome.For(day != null && day.atmosphere != null ? day.atmosphere.playerView : Camera.main);
        private void OnGUI()
        {
            if (Active != this || source == null || source.island == null || source.player == null) return;
            float scale = Mathf.Clamp(Screen.height / 850f, .78f, 1.35f);
            Styles(scale);
            int depth = GUI.depth;
            GUI.depth = -800;
            if (!open)
            {
                if (!Allowed()) { GUI.depth = depth; return; }
                OnGUIRoute();
                // The compact map owns its markers and footer, avoiding duplicate labels.
                GUI.depth = depth;
                return;
            }
            Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(.006f, .018f, .025f, .64f));
            float margin = Mathf.Clamp(Screen.height * .035f, 12, 38);
            var panel = new Rect(margin, margin, Screen.width - margin * 2, Screen.height - margin * 2);
            Chrome.Panel(panel, 15 * scale, new Color(.07f, .13f, .17f, .66f));
            GUI.Label(new Rect(panel.x + 24 * scale, panel.y + 15 * scale, panel.width - 110 * scale, 35 * scale), "BẢN ĐỒ ISLAND LIFE", title);
            if (Button(new Rect(panel.xMax - 61 * scale, panel.y + 14 * scale, 39 * scale, 34 * scale), "×", false, scale)) { Close(); GUI.depth = depth; return; }
            if(panel.width>620&&day!=null&&day.Objective!=null&&Button(new Rect(panel.xMax-221*scale,panel.y+14*scale,150*scale,34*scale),"Đến nhiệm vụ",false,scale))
                FocusDestination(day.Objective.position,"Nhiệm vụ hiện tại");
            float rail = Mathf.Min(245 * scale, panel.width * .30f);
            float top = panel.y + 66 * scale, available = panel.height - 124 * scale;
            float side = Mathf.Max(50, Mathf.Min(panel.width - rail - 65 * scale, available));
            var content = new Rect(panel.x + rail + 42 * scale, top, panel.width - rail - 64 * scale, available);
            mapRect = new Rect(content.center.x - side * .5f, content.center.y - side * .5f, side, side);
            DrawMap(scale);
            float x = panel.x + 20 * scale, width = rail;
            GUI.Label(new Rect(x, top, width, 27 * scale), "HIỂN THỊ", heading);
            string[] labels = { "Địa điểm", "Cư dân", "Bến thuyền", "Nhiệm vụ" };
            for (int i = 0; i < labels.Length; i++)
                if (Button(new Rect(x, top + (34 + i * 42) * scale, width, 34 * scale), (layers[i] ? "●  " : "○  ") + labels[i] + " (" + MarkerCountForLayer((MapLayer)i) + ")", layers[i], scale)) layers[i] = !layers[i];
            float y = top + 215 * scale;
            if (Button(new Rect(x, y, width, 34 * scale), "Về vị trí của tôi", false, scale)) CenterOnPlayer();
            if (Button(new Rect(x, y + 42 * scale, width, 34 * scale), "Xem toàn đảo", false, scale)) ResetView();
            GUI.Label(new Rect(x, y + 90 * scale, width, 22 * scale), "Phóng to  " + zoom.ToString("F1") + "×", body);
            SetZoom(GUI.HorizontalSlider(new Rect(x + 3 * scale, y + 121 * scale, width - 6 * scale, 20 * scale), zoom, 1, 4));
            float info = y + 155 * scale;
            GUI.Label(new Rect(x, info, width, 68 * scale), string.IsNullOrEmpty(hoveredName) ? SelectedName : hoveredName, heading);
            if (HasWaypoint)
            {
                GUI.Label(new Rect(x, info + 65 * scale, width, 48 * scale), DistanceLabel() + "\nX " + Waypoint.x.ToString("F1") + "  Z " + Waypoint.z.ToString("F1"), body);
                if (Button(new Rect(x, info + 118 * scale, width, 32 * scale), "Xóa điểm đánh dấu", false, scale)) ClearWaypoint();
            }
            DrawQuickDestinations(panel, top, scale);
            GUI.Label(new Rect(mapRect.x + 8 * scale, mapRect.y + 7 * scale, 85 * scale, 20 * scale), "BẮC ↑", small);
            GUI.Label(new Rect(panel.x + 23 * scale, panel.yMax - 40 * scale, panel.width - 46 * scale, 30 * scale), "Bấm chọn điểm đến  ·  Cuộn để phóng to  ·  Kéo chuột phải để dịch  ·  Tab / Esc để đóng", small);
            HandleMapInput();
            GUI.depth = depth;
        }

        private void FocusDestination(Vector3 world, string label)
        {
            SetWaypoint(world, label);
            zoom = Mathf.Max(1.8f, zoom);
            centerUV = source.PositionFor(world);
            ClampView();
        }
        private void DrawQuickDestinations(Rect panel, float top, float scale)
        {
            // Chỉ dùng khoảng trống bên phải; màn hình nhỏ giữ nguyên bản đồ và các bộ lọc.
            if (panel.width < 1100 || panel.xMax - mapRect.xMax <= 180 * scale + 28) return;
            float x = mapRect.xMax + 18 * scale;
            float width = Mathf.Min(240 * scale, panel.xMax - x - 20 * scale);
            GUI.Label(new Rect(x, top, width, 28 * scale), "ĐIỂM ĐẾN NHANH", heading);
            float y = top + 36 * scale;
            var objective = day != null ? day.Objective : null;
            bool enabled = GUI.enabled;
            GUI.enabled = enabled && objective != null;
            if (Button(new Rect(x, y, width, 34 * scale), "Mục tiêu hiện tại", objective != null && HasWaypoint && (Waypoint - objective.position).sqrMagnitude < .01f, scale))
                FocusDestination(objective.position, "Nhiệm vụ hiện tại");
            GUI.enabled = enabled;
            y += 43 * scale;
            if (day != null && day.notes != null && day.notes.landingPoints != null)
                for (int i = 0; i < day.notes.landingPoints.Length; i++)
                {
                    var dock = day.notes.landingPoints[i];
                    string label = day.notes.destinations != null && i < day.notes.destinations.Length && !string.IsNullOrEmpty(day.notes.destinations[i])
                        ? day.notes.destinations[i] : "Bến " + (i + 1);
                    GUI.enabled = enabled && dock != null;
                    if (Button(new Rect(x, y, width, 34 * scale), label, dock != null && HasWaypoint && (Waypoint - dock.position).sqrMagnitude < .01f, scale))
                        FocusDestination(dock.position, label);
                    GUI.enabled = enabled;
                    y += 43 * scale;
                }
            if (cabin != null)
            {
                // Tên này là root nhà ngoài đảo; loại vị trí phòng nội thất nằm xa bản đồ.
                var uv = source.PositionFor(cabin.position);
                if (cabin.position.y < 30 && uv.x >= 0 && uv.x <= 1 && uv.y >= 0 && uv.y <= 1)
                {
                    if (Button(new Rect(x, y, width, 34 * scale), "Nhà Vọng Triều", HasWaypoint && (Waypoint - cabin.position).sqrMagnitude < .01f, scale))
                        FocusDestination(cabin.position, "Nhà Vọng Triều");
                    y += 43 * scale;
                }
            }
            GUI.Label(new Rect(x, y + 12 * scale, width, 78 * scale), "Chọn điểm đến để đặt mốc và xem vị trí trên đảo.", body);
        }

        private string DistanceLabel()
        {
            return RouteSummary;
        }
        private void DrawMap(float scale)
        {
            hoveredName = null;
            Fill(mapRect, new Color(.035f, .12f, .17f, 1), 5 * scale);
            GUI.BeginGroup(mapRect);
            float size = mapRect.width * zoom;
            GUI.DrawTexture(new Rect(mapRect.width * .5f - centerUV.x * size, mapRect.height * .5f - centerUV.y * size, size, size), source.island, ScaleMode.StretchToFill, true);
            for (int i = 1; i < 4; i++)
            {
                float gx = mapRect.width * .5f + (i * .25f - centerUV.x) * size;
                float gy = mapRect.height * .5f + (i * .25f - centerUV.y) * size;
                Fill(new Rect(gx, 0, 1, mapRect.height), new Color(1, 1, 1, .045f));
                Fill(new Rect(0, gy, mapRect.width, 1), new Color(1, 1, 1, .045f));
            }
            if (HasWaypoint)
            {
                DrawRouteMap(scale);
            }
            VisibleMarkerCount = 0;
            foreach (var marker in markers)
            {
                if (!layers[(int)marker.layer]) continue;
                var point = ScreenForWorld(marker.world) - mapRect.position;
                if (point.x < 0 || point.y < 0 || point.x > mapRect.width || point.y > mapRect.height) continue;
                VisibleMarkerCount++;
                float diameter = (marker.layer == MapLayer.Residents ? 6 : marker.layer == MapLayer.Quest ? 17 : 13) * scale;
                var rect = new Rect(point.x - diameter * .5f, point.y - diameter * .5f, diameter, diameter);
                Color tint = marker.layer == MapLayer.Quest ? new Color(1, .77f, .32f) : marker.layer == MapLayer.Residents ? new Color(.86f, .91f, .82f) : new Color(.65f, .91f, .95f);
                if (marker.layer == MapLayer.Quest) Fill(new Rect(rect.x - 3 * scale, rect.y - 3 * scale, rect.width + 6 * scale, rect.height + 6 * scale), new Color(1, .7f, .2f, .2f + .08f * Mathf.Sin(Time.unscaledTime * 3)), diameter);
                if (source.icons != null && marker.icon >= 0 && marker.icon < source.icons.Length && source.icons[marker.icon] != null)
                {
                    var previous = GUI.color;
                    GUI.color = tint;
                    GUI.DrawTexture(rect, source.icons[marker.icon], ScaleMode.StretchToFill, true);
                    GUI.color = previous;
                }
                else Fill(rect, tint, diameter);
                if (new Rect(rect.x - 5 * scale, rect.y - 5 * scale, rect.width + 10 * scale, rect.height + 10 * scale).Contains(Event.current.mousePosition)) hoveredName = marker.label;
            }
            if (HasWaypoint)
            {
                var pin = ScreenForWorld(Waypoint) - mapRect.position;
                Fill(new Rect(pin.x - 6 * scale, pin.y - 6 * scale, 12 * scale, 12 * scale), new Color(1, .75f, .27f), 6 * scale);
                Fill(new Rect(pin.x - 2 * scale, pin.y - 2 * scale, 4 * scale, 4 * scale), new Color(.1f, .15f, .16f), 2 * scale);
            }
            var player = ScreenForWorld(PlayerOnMap) - mapRect.position;
            float playerSize = 19 * scale;
            var matrix = GUI.matrix;
            GUIUtility.RotateAroundPivot(NavigationHeading, player);
            if (source.icons != null && source.icons.Length > 0 && source.icons[0] != null)
                GUI.DrawTexture(new Rect(player.x - playerSize * .5f, player.y - playerSize * .5f, playerSize, playerSize), source.icons[0]);
            else Fill(new Rect(player.x - 5 * scale, player.y - 5 * scale, 10 * scale, 10 * scale), Color.cyan, 5 * scale);
            GUI.matrix = matrix;
            GUI.EndGroup();
        }
        private static void DrawLine(Vector2 a, Vector2 b, Color color, float width)
        {
            var delta = b - a;
            if (delta.sqrMagnitude < .01f) return;
            var old = GUI.matrix;
            GUIUtility.RotateAroundPivot(Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg, a);
            Fill(new Rect(a.x, a.y - width * .5f, delta.magnitude, width), color);
            GUI.matrix = old;
        }
        private void HandleMapInput()
        {
            var e = Event.current;
            if (e.type == EventType.MouseUp && e.button == 1) { panning = false; return; }
            if (e.type == EventType.MouseDrag && panning)
            {
                centerUV -= e.delta / (mapRect.width * zoom);
                ClampView();
                e.Use();
                return;
            }
            if (!mapRect.Contains(e.mousePosition)) return;
            if (e.type == EventType.ScrollWheel)
            {
                var anchor = centerUV + (e.mousePosition - mapRect.center) / (mapRect.width * zoom);
                zoom = Mathf.Clamp(zoom * Mathf.Exp(-e.delta.y * .10f), 1, 4);
                centerUV = anchor - (e.mousePosition - mapRect.center) / (mapRect.width * zoom);
                ClampView();
                e.Use();
            }
            else if (e.type == EventType.MouseDown && e.button == 1) { panning = true; e.Use(); }
            else if (e.type == EventType.MouseDown && e.button == 0)
            {
                Marker closest = null;
                float nearest = 15 * Mathf.Clamp(Screen.height / 850f, .78f, 1.35f);
                foreach (var marker in markers)
                {
                    if (!layers[(int)marker.layer]) continue;
                    float distance = Vector2.Distance(ScreenForWorld(marker.world), e.mousePosition);
                    if (distance < nearest) { nearest = distance; closest = marker; }
                }
                if (closest != null) SetWaypoint(closest.world, closest.label);
                else if (TryMapPoint(e.mousePosition, out var world)) SetWaypoint(world);
                e.Use();
            }
        }
    }
}




