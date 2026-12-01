using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace IslandSurvival.EditorTools
{
    public static class ModelAssetGenerator
    {
        public static void GenerateAllModels()
        {
            GenerateBioluminescentMushrooms();
            GenerateStoneLighthouse();
            GenerateRuinsAndMonoliths();
            GenerateCampsiteProps();

            AssetDatabase.Refresh();
        }

        private static void GenerateBioluminescentMushrooms()
        {
            string path = "Assets/Art/Props/BioluminescentMushroom_Cluster.obj";
            string mtlPath = "Assets/Art/Props/BioluminescentMushroom_Cluster.mtl";
            var sb = new StringBuilder();
            sb.AppendLine("mtllib BioluminescentMushroom_Cluster.mtl");

            int vOffset = 1;

            // Mushroom 1 (Large Cyan, center)
            AddMushroom(sb, ref vOffset, new Vector3(0f, 0f, 0f), 0.35f, 0.55f, "Mat_Mushroom_Cyan", "Mat_Mushroom_Stalk");
            // Mushroom 2 (Medium Purple, left)
            AddMushroom(sb, ref vOffset, new Vector3(-0.45f, 0f, 0.2f), 0.26f, 0.40f, "Mat_Mushroom_Purple", "Mat_Mushroom_Stalk");
            // Mushroom 3 (Small Yellow, right)
            AddMushroom(sb, ref vOffset, new Vector3(0.40f, 0f, -0.25f), 0.20f, 0.32f, "Mat_Mushroom_Yellow", "Mat_Mushroom_Stalk");
            // Mushroom 4 (Cyan, back)
            AddMushroom(sb, ref vOffset, new Vector3(0.15f, 0f, 0.50f), 0.28f, 0.48f, "Mat_Mushroom_Cyan", "Mat_Mushroom_Stalk");
            // Mushroom 5 (Purple, front)
            AddMushroom(sb, ref vOffset, new Vector3(-0.25f, 0f, -0.42f), 0.18f, 0.26f, "Mat_Mushroom_Purple", "Mat_Mushroom_Stalk");

            File.WriteAllText(path, sb.ToString());

            // MTL
            var mtl = new StringBuilder();
            mtl.AppendLine("newmtl Mat_Mushroom_Cyan\nKd 0.15 0.90 1.0\nKe 0.30 1.80 2.20");
            mtl.AppendLine("newmtl Mat_Mushroom_Purple\nKd 0.85 0.25 1.0\nKe 1.60 0.45 2.00");
            mtl.AppendLine("newmtl Mat_Mushroom_Yellow\nKd 1.0 0.95 0.40\nKe 1.80 1.60 0.50");
            mtl.AppendLine("newmtl Mat_Mushroom_Stalk\nKd 0.90 0.88 0.82\nKe 0.1 0.1 0.1");
            File.WriteAllText(mtlPath, mtl.ToString());
        }

        private static void AddMushroom(StringBuilder sb, ref int vOffset, Vector3 center, float capRadius, float height, string capMat, string stalkMat)
        {
            int segments = 10;
            float stalkRadius = capRadius * 0.28f;
            float stalkHeight = height * 0.72f;

            // Stalk cylinder
            sb.AppendLine($"usemtl {stalkMat}");
            int stalkBase = vOffset;
            for (int i = 0; i < segments; i++)
            {
                float a = (i / (float)segments) * Mathf.PI * 2f;
                float x = Mathf.Cos(a) * stalkRadius;
                float z = Mathf.Sin(a) * stalkRadius;
                sb.AppendLine($"v {center.x + x:F4} {center.y:F4} {center.z + z:F4}");
                sb.AppendLine($"v {center.x + x * 0.85f:F4} {center.y + stalkHeight:F4} {center.z + z * 0.85f:F4}");
            }
            for (int i = 0; i < segments; i++)
            {
                int next = (i + 1) % segments;
                int b0 = stalkBase + i * 2;
                int t0 = b0 + 1;
                int b1 = stalkBase + next * 2;
                int t1 = b1 + 1;
                sb.AppendLine($"f {b0} {b1} {t1}");
                sb.AppendLine($"f {b0} {t1} {t0}");
            }
            vOffset += segments * 2;

            // Cap dome
            sb.AppendLine($"usemtl {capMat}");
            int capCenterTop = vOffset;
            sb.AppendLine($"v {center.x:F4} {center.y + height:F4} {center.z:F4}");
            vOffset++;

            int capRing = vOffset;
            for (int i = 0; i < segments; i++)
            {
                float a = (i / (float)segments) * Mathf.PI * 2f;
                float x = Mathf.Cos(a) * capRadius;
                float z = Mathf.Sin(a) * capRadius;
                sb.AppendLine($"v {center.x + x:F4} {center.y + stalkHeight * 0.9f:F4} {center.z + z:F4}");
            }
            for (int i = 0; i < segments; i++)
            {
                int next = (i + 1) % segments;
                sb.AppendLine($"f {capCenterTop} {capRing + i} {capRing + next}");
            }
            vOffset += segments;
        }

        private static void GenerateStoneLighthouse()
        {
            string path = "Assets/Art/Buildings/StoneLighthouse.obj";
            string mtlPath = "Assets/Art/Buildings/StoneLighthouse.mtl";
            var sb = new StringBuilder();
            sb.AppendLine("mtllib StoneLighthouse.mtl");

            int vOffset = 1;
            int segments = 12;

            // 1. Octagonal stone base (height 0 to 2.5m, radius 4.0m)
            sb.AppendLine("usemtl Mat_Lighthouse_Stone");
            int baseStart = vOffset;
            for (int i = 0; i < segments; i++)
            {
                float a = (i / (float)segments) * Mathf.PI * 2f;
                sb.AppendLine($"v {Mathf.Cos(a) * 4.0f:F4} 0.0000 {Mathf.Sin(a) * 4.0f:F4}");
                sb.AppendLine($"v {Mathf.Cos(a) * 3.6f:F4} 2.5000 {Mathf.Sin(a) * 3.6f:F4}");
            }
            for (int i = 0; i < segments; i++)
            {
                int next = (i + 1) % segments;
                int b0 = baseStart + i * 2;
                int t0 = b0 + 1;
                int b1 = baseStart + next * 2;
                int t1 = b1 + 1;
                sb.AppendLine($"f {b0} {b1} {t1}");
                sb.AppendLine($"f {b0} {t1} {t0}");
            }
            vOffset += segments * 2;

            // 2. Tapered tower shaft (height 2.5 to 14.0m, radius 3.6m to 2.2m)
            int towerStart = vOffset;
            for (int i = 0; i < segments; i++)
            {
                float a = (i / (float)segments) * Mathf.PI * 2f;
                sb.AppendLine($"v {Mathf.Cos(a) * 3.6f:F4} 2.5000 {Mathf.Sin(a) * 3.6f:F4}");
                sb.AppendLine($"v {Mathf.Cos(a) * 2.2f:F4} 14.0000 {Mathf.Sin(a) * 2.2f:F4}");
            }
            for (int i = 0; i < segments; i++)
            {
                int next = (i + 1) % segments;
                int b0 = towerStart + i * 2;
                int t0 = b0 + 1;
                int b1 = towerStart + next * 2;
                int t1 = b1 + 1;
                sb.AppendLine($"f {b0} {b1} {t1}");
                sb.AppendLine($"f {b0} {t1} {t0}");
            }
            vOffset += segments * 2;

            // 3. Observation gallery / balcony (height 14.0 to 14.6m, radius 2.8m)
            int balcStart = vOffset;
            for (int i = 0; i < segments; i++)
            {
                float a = (i / (float)segments) * Mathf.PI * 2f;
                sb.AppendLine($"v {Mathf.Cos(a) * 2.8f:F4} 14.0000 {Mathf.Sin(a) * 2.8f:F4}");
                sb.AppendLine($"v {Mathf.Cos(a) * 2.8f:F4} 14.6000 {Mathf.Sin(a) * 2.8f:F4}");
            }
            for (int i = 0; i < segments; i++)
            {
                int next = (i + 1) % segments;
                int b0 = balcStart + i * 2;
                int t0 = b0 + 1;
                int b1 = balcStart + next * 2;
                int t1 = b1 + 1;
                sb.AppendLine($"f {b0} {b1} {t1}");
                sb.AppendLine($"f {b0} {t1} {t0}");
            }
            vOffset += segments * 2;

            // 4. Lantern glass room (height 14.6 to 17.5m, radius 1.8m)
            sb.AppendLine("usemtl Mat_Lighthouse_Glass");
            int glassStart = vOffset;
            for (int i = 0; i < segments; i++)
            {
                float a = (i / (float)segments) * Mathf.PI * 2f;
                sb.AppendLine($"v {Mathf.Cos(a) * 1.8f:F4} 14.6000 {Mathf.Sin(a) * 1.8f:F4}");
                sb.AppendLine($"v {Mathf.Cos(a) * 1.8f:F4} 17.5000 {Mathf.Sin(a) * 1.8f:F4}");
            }
            for (int i = 0; i < segments; i++)
            {
                int next = (i + 1) % segments;
                int b0 = glassStart + i * 2;
                int t0 = b0 + 1;
                int b1 = glassStart + next * 2;
                int t1 = b1 + 1;
                sb.AppendLine($"f {b0} {b1} {t1}");
                sb.AppendLine($"f {b0} {t1} {t0}");
            }
            vOffset += segments * 2;

            // 5. Copper cupola dome roof (height 17.5 to 19.5m)
            sb.AppendLine("usemtl Mat_Lighthouse_Copper");
            int apex = vOffset;
            sb.AppendLine("v 0.0000 19.5000 0.0000");
            vOffset++;

            int roofRing = vOffset;
            for (int i = 0; i < segments; i++)
            {
                float a = (i / (float)segments) * Mathf.PI * 2f;
                sb.AppendLine($"v {Mathf.Cos(a) * 2.0f:F4} 17.5000 {Mathf.Sin(a) * 2.0f:F4}");
            }
            for (int i = 0; i < segments; i++)
            {
                int next = (i + 1) % segments;
                sb.AppendLine($"f {apex} {roofRing + i} {roofRing + next}");
            }
            vOffset += segments;

            File.WriteAllText(path, sb.ToString());

            // MTL
            var mtl = new StringBuilder();
            mtl.AppendLine("newmtl Mat_Lighthouse_Stone\nKd 0.82 0.78 0.72\nKs 0.1 0.1 0.1");
            mtl.AppendLine("newmtl Mat_Lighthouse_Glass\nKd 0.35 0.75 0.85\nKe 0.8 0.9 1.0\nd 0.75");
            mtl.AppendLine("newmtl Mat_Lighthouse_Copper\nKd 0.28 0.55 0.45\nKs 0.2 0.2 0.2");
            File.WriteAllText(mtlPath, mtl.ToString());
        }

        private static void GenerateRuinsAndMonoliths()
        {
            // 1. Ruined Stone Column (Classical fluted ruin with cracks, Ref Image 3)
            string colPath = "Assets/Art/Buildings/RuinedStoneColumn.obj";
            string colMtl = "Assets/Art/Buildings/RuinedStoneColumn.mtl";
            var sb = new StringBuilder();
            sb.AppendLine("mtllib RuinedStoneColumn.mtl\nusemtl Mat_Ruined_Stone");

            int segments = 10;
            int vOffset = 1;
            // Pedestal box
            AddBox(sb, ref vOffset, new Vector3(0f, 0.25f, 0f), new Vector3(1.2f, 0.5f, 1.2f));

            // Column shaft with broken angle top
            int baseRing = vOffset;
            for (int i = 0; i < segments; i++)
            {
                float a = (i / (float)segments) * Mathf.PI * 2f;
                float x = Mathf.Cos(a) * 0.42f;
                float z = Mathf.Sin(a) * 0.42f;
                float topY = 2.8f + Mathf.Sin(a) * 0.35f; // Broken jagged top!
                sb.AppendLine($"v {x:F4} 0.5000 {z:F4}");
                sb.AppendLine($"v {x:F4} {topY:F4} {z:F4}");
            }
            for (int i = 0; i < segments; i++)
            {
                int next = (i + 1) % segments;
                int b0 = baseRing + i * 2;
                int t0 = b0 + 1;
                int b1 = baseRing + next * 2;
                int t1 = b1 + 1;
                sb.AppendLine($"f {b0} {b1} {t1}");
                sb.AppendLine($"f {b0} {t1} {t0}");
            }
            vOffset += segments * 2;

            File.WriteAllText(colPath, sb.ToString());
            File.WriteAllText(colMtl, "newmtl Mat_Ruined_Stone\nKd 0.62 0.65 0.60\nKs 0.1 0.1 0.1");

            // 2. Ancient Stone Tablet (Carved monolith, Ref Image 3)
            string tabPath = "Assets/Art/Buildings/AncientStoneTablet.obj";
            string tabMtl = "Assets/Art/Buildings/AncientStoneTablet.mtl";
            var sbt = new StringBuilder();
            sbt.AppendLine("mtllib AncientStoneTablet.mtl\nusemtl Mat_Ruined_Stone");
            int vTab = 1;
            AddBox(sbt, ref vTab, new Vector3(0f, 0.9f, 0f), new Vector3(0.9f, 1.8f, 0.28f));
            File.WriteAllText(tabPath, sbt.ToString());
            File.WriteAllText(tabMtl, "newmtl Mat_Ruined_Stone\nKd 0.58 0.62 0.58\nKs 0.1 0.1 0.1");
        }

        private static void GenerateCampsiteProps()
        {
            // 1. Fish Drying Rack (Ref Image 2)
            string fishPath = "Assets/Art/Props/FishDryingRack_Full.obj";
            string fishMtl = "Assets/Art/Props/FishDryingRack_Full.mtl";
            var sb = new StringBuilder();
            sb.AppendLine("mtllib FishDryingRack_Full.mtl");

            int vOffset = 1;
            sb.AppendLine("usemtl Mat_Camp_Wood");
            // 2 A-frame legs
            AddBox(sb, ref vOffset, new Vector3(-1.2f, 0.9f, -0.2f), new Vector3(0.12f, 1.8f, 0.12f));
            AddBox(sb, ref vOffset, new Vector3(-1.2f, 0.9f, 0.2f), new Vector3(0.12f, 1.8f, 0.12f));
            AddBox(sb, ref vOffset, new Vector3(1.2f, 0.9f, -0.2f), new Vector3(0.12f, 1.8f, 0.12f));
            AddBox(sb, ref vOffset, new Vector3(1.2f, 0.9f, 0.2f), new Vector3(0.12f, 1.8f, 0.12f));
            // Horizontal hanging pole
            AddBox(sb, ref vOffset, new Vector3(0f, 1.6f, 0f), new Vector3(2.6f, 0.10f, 0.10f));

            // Hanging fish models
            sb.AppendLine("usemtl Mat_Camp_Fish");
            for (int i = 0; i < 4; i++)
            {
                float x = -0.75f + i * 0.5f;
                AddBox(sb, ref vOffset, new Vector3(x, 1.15f, 0f), new Vector3(0.16f, 0.55f, 0.08f));
            }

            File.WriteAllText(fishPath, sb.ToString());
            var mtlF = new StringBuilder();
            mtlF.AppendLine("newmtl Mat_Camp_Wood\nKd 0.45 0.32 0.20\nKs 0.05 0.05 0.05");
            mtlF.AppendLine("newmtl Mat_Camp_Fish\nKd 0.35 0.55 0.65\nKs 0.2 0.2 0.2");
            File.WriteAllText(fishMtl, mtlF.ToString());

            // 2. Weapon Rack with Spears (Ref Image 2)
            string wpnPath = "Assets/Art/Props/WeaponRack_Spears.obj";
            string wpnMtl = "Assets/Art/Props/WeaponRack_Spears.mtl";
            var sbW = new StringBuilder();
            sbW.AppendLine("mtllib WeaponRack_Spears.mtl");
            int vW = 1;
            sbW.AppendLine("usemtl Mat_Camp_Wood");
            AddBox(sbW, ref vW, new Vector3(-0.6f, 0.7f, 0f), new Vector3(0.10f, 1.4f, 0.10f));
            AddBox(sbW, ref vW, new Vector3(0.6f, 0.7f, 0f), new Vector3(0.10f, 1.4f, 0.10f));
            AddBox(sbW, ref vW, new Vector3(0f, 0.8f, 0f), new Vector3(1.3f, 0.08f, 0.08f));
            // Spears
            for (int i = 0; i < 3; i++)
            {
                float x = -0.35f + i * 0.35f;
                AddBox(sbW, ref vW, new Vector3(x, 1.0f, 0f), new Vector3(0.06f, 2.0f, 0.06f));
            }
            File.WriteAllText(wpnPath, sbW.ToString());
            File.WriteAllText(wpnMtl, "newmtl Mat_Camp_Wood\nKd 0.45 0.32 0.20\nKs 0.05 0.05 0.05");

            // 3. Log Seat (Ref Image 2)
            string logPath = "Assets/Art/Props/CampLogSeat.obj";
            string logMtl = "Assets/Art/Props/CampLogSeat.mtl";
            var sbL = new StringBuilder();
            sbL.AppendLine("mtllib CampLogSeat.mtl\nusemtl Mat_Camp_Wood");
            int vL = 1;
            AddBox(sbL, ref vL, new Vector3(0f, 0.22f, 0f), new Vector3(0.45f, 0.44f, 0.45f));
            File.WriteAllText(logPath, sbL.ToString());
            File.WriteAllText(logMtl, "newmtl Mat_Camp_Wood\nKd 0.42 0.28 0.16\nKs 0.05 0.05 0.05");

            // 4. Pelt Drying Frame (Ref Image 2)
            string peltPath = "Assets/Art/Props/PeltDryingFrame.obj";
            string peltMtl = "Assets/Art/Props/PeltDryingFrame.mtl";
            var sbP = new StringBuilder();
            sbP.AppendLine("mtllib PeltDryingFrame.mtl");
            int vP = 1;
            sbP.AppendLine("usemtl Mat_Camp_Wood");
            // Wooden frame
            AddBox(sbP, ref vP, new Vector3(-0.8f, 0.9f, 0f), new Vector3(0.10f, 1.8f, 0.10f));
            AddBox(sbP, ref vP, new Vector3(0.8f, 0.9f, 0f), new Vector3(0.10f, 1.8f, 0.10f));
            AddBox(sbP, ref vP, new Vector3(0f, 1.7f, 0f), new Vector3(1.7f, 0.08f, 0.08f));
            AddBox(sbP, ref vP, new Vector3(0f, 0.2f, 0f), new Vector3(1.7f, 0.08f, 0.08f));
            // Stretched pelt
            sbP.AppendLine("usemtl Mat_Camp_Pelt");
            AddBox(sbP, ref vP, new Vector3(0f, 0.95f, 0f), new Vector3(1.2f, 1.2f, 0.04f));
            File.WriteAllText(peltPath, sbP.ToString());
            File.WriteAllText(peltMtl, "newmtl Mat_Camp_Wood\nKd 0.42 0.28 0.16\nnewmtl Mat_Camp_Pelt\nKd 0.65 0.42 0.26");

            // 5. Clay Pot (Ref Image 2)
            string potPath = "Assets/Art/Props/ClayPot.obj";
            string potMtl = "Assets/Art/Props/ClayPot.mtl";
            var sbPot = new StringBuilder();
            sbPot.AppendLine("mtllib ClayPot.mtl\nusemtl Mat_Clay_Pot");
            int vPot = 1;
            AddBox(sbPot, ref vPot, new Vector3(0f, 0.24f, 0f), new Vector3(0.36f, 0.48f, 0.36f));
            AddBox(sbPot, ref vPot, new Vector3(0f, 0.48f, 0f), new Vector3(0.24f, 0.12f, 0.24f));
            File.WriteAllText(potPath, sbPot.ToString());
            File.WriteAllText(potMtl, "newmtl Mat_Clay_Pot\nKd 0.76 0.40 0.22");
        }

        private static void AddBox(StringBuilder sb, ref int vOffset, Vector3 center, Vector3 size)
        {
            Vector3 h = size * 0.5f;
            int b = vOffset;
            sb.AppendLine($"v {center.x - h.x:F4} {center.y - h.y:F4} {center.z - h.z:F4}"); // 0
            sb.AppendLine($"v {center.x + h.x:F4} {center.y - h.y:F4} {center.z - h.z:F4}"); // 1
            sb.AppendLine($"v {center.x + h.x:F4} {center.y + h.y:F4} {center.z - h.z:F4}"); // 2
            sb.AppendLine($"v {center.x - h.x:F4} {center.y + h.y:F4} {center.z - h.z:F4}"); // 3
            sb.AppendLine($"v {center.x - h.x:F4} {center.y - h.y:F4} {center.z + h.z:F4}"); // 4
            sb.AppendLine($"v {center.x + h.x:F4} {center.y - h.y:F4} {center.z + h.z:F4}"); // 5
            sb.AppendLine($"v {center.x + h.x:F4} {center.y + h.y:F4} {center.z + h.z:F4}"); // 6
            sb.AppendLine($"v {center.x - h.x:F4} {center.y + h.y:F4} {center.z + h.z:F4}"); // 7

            // 6 quads
            sb.AppendLine($"f {b} {b+2} {b+1}\nf {b} {b+3} {b+2}"); // Front
            sb.AppendLine($"f {b+4} {b+5} {b+6}\nf {b+4} {b+6} {b+7}"); // Back
            sb.AppendLine($"f {b} {b+4} {b+7}\nf {b} {b+7} {b+3}"); // Left
            sb.AppendLine($"f {b+1} {b+2} {b+6}\nf {b+1} {b+6} {b+5}"); // Right
            sb.AppendLine($"f {b+3} {b+7} {b+6}\nf {b+3} {b+6} {b+2}"); // Top
            sb.AppendLine($"f {b} {b+1} {b+5}\nf {b} {b+5} {b+4}"); // Bottom

            vOffset += 8;
        }
    }
}
