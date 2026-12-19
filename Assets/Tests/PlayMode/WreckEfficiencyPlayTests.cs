using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace TreadShred.Screens.Tests
{
    public sealed class WreckEfficiencyPlayTests
    {
        private static GameObject BuildTank(out Material tankMaterial)
        {
            var tank = new GameObject("Leak Check Tank");
            tankMaterial = new Material(Shader.Find("Standard")) { color = new Color(0.6f, 0.3f, 0.2f) };
            var source = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var sourceMesh = source.GetComponent<MeshFilter>().sharedMesh;
            foreach (var (name, scale, height) in new[] { ("Hull", new Vector3(3f, 1f, 4f), 0.5f), ("Turret", new Vector3(1.5f, 0.6f, 1.5f), 1.3f) })
            {
                var part = new GameObject(name);
                part.transform.SetParent(tank.transform, false);
                part.transform.localPosition = Vector3.up * height;
                part.transform.localScale = scale;
                var mesh = Object.Instantiate(sourceMesh);
                mesh.name = name.ToLowerInvariant();
                part.AddComponent<MeshFilter>().sharedMesh = mesh;
                part.AddComponent<MeshRenderer>().sharedMaterial = tankMaterial;
            }
            Object.Destroy(source);
            return tank;
        }

        [UnityTest(Description = "D-027-AC-02: wreck sparks share one mesh and material, decals share cached materials, and every cloned armor material is destroyed when the wreck clears")]
        public IEnumerator WreckReusesSharedAssetsAndFreesClonedMaterials()
        {
            Time.timeScale = 1f;
            var tank = BuildTank(out var tankMaterial);
            try
            {
                TreadShredWreck.Spawn(tank, null);
                Object.Destroy(tank);
                yield return new WaitForSeconds(0.1f);

                var sparks = Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None)
                    .Where(r => r.name == "Tread Shred Spark").ToArray();
                Assert.GreaterOrEqual(sparks.Length, 20, "sparks spawned");

                var firstSparkMesh = sparks[0].GetComponent<MeshFilter>().sharedMesh;
                var firstSparkMaterial = sparks[0].sharedMaterial;
                Assert.IsNotNull(firstSparkMesh);
                Assert.IsNotNull(firstSparkMaterial);
                Assert.IsTrue(sparks.All(r => r.GetComponent<MeshFilter>().sharedMesh == firstSparkMesh),
                    "every spark shares one cached mesh");
                Assert.IsTrue(sparks.All(r => r.sharedMaterial == firstSparkMaterial),
                    "every spark shares one cached material");

                var scorch = GameObject.Find("Tread Shred Scorch");
                var ring = GameObject.Find("Tread Shred Blast Ring");
                Assert.IsNotNull(scorch);
                Assert.IsNotNull(ring);
                Assert.AreEqual(TreadShredDecal.Disc, scorch.GetComponent<Renderer>().sharedMaterial.mainTexture);
                Assert.AreEqual(TreadShredDecal.Ring, ring.GetComponent<Renderer>().sharedMaterial.mainTexture);

                var clonedArmorMaterials = new List<Material>();
                foreach (var renderer in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
                {
                    if (renderer.name.EndsWith(" fragment") || renderer.name.EndsWith(" wreck"))
                        clonedArmorMaterials.AddRange(renderer.sharedMaterials);
                }
                Assert.IsNotEmpty(clonedArmorMaterials, "armor pieces exist");

                yield return new WaitForSeconds(5f);
                foreach (var material in clonedArmorMaterials)
                    Assert.IsTrue(material == null, "cloned armor material must be destroyed with its debris piece");
            }
            finally
            {
                if (tankMaterial != null)
                    Object.Destroy(tankMaterial);
            }
        }
    }
}
