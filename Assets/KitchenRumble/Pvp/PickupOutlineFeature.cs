using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace KitchenRumble.Pvp
{
    public static class PickupOutlines
    {
        public static readonly List<Renderer> Targets = new List<Renderer>();
        public static Material Material;

        public static void Clear() => Targets.Clear();

        public static void Draw(RasterCommandBuffer cmd)
        {
            if (Material == null)
            {
                var shader = Shader.Find("KitchenRumble/PickupOutline");
                if (shader == null) return;
                Material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            }
            for (int i = 0; i < Targets.Count; i++)
            {
                var renderer = Targets[i];
                if (renderer == null || !renderer.enabled) continue;
                int submeshes = SubMeshCount(renderer);
                for (int submesh = 0; submesh < submeshes; submesh++)
                    cmd.DrawRenderer(renderer, Material, submesh, 0);
            }
        }

        static int SubMeshCount(Renderer renderer)
        {
            Mesh mesh = null;
            if (renderer is SkinnedMeshRenderer skinned) mesh = skinned.sharedMesh;
            else mesh = renderer.GetComponent<MeshFilter>()?.sharedMesh;
            return mesh != null ? Mathf.Max(1, mesh.subMeshCount) : 1;
        }
    }

    public sealed class PickupOutlineFeature : ScriptableRendererFeature
    {
        sealed class Pass : ScriptableRenderPass
        {
            sealed class PassData { }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                if (PickupOutlines.Targets.Count == 0) return;
                var cameraData = frameData.Get<UniversalCameraData>();
                if (cameraData.cameraType != CameraType.Game || cameraData.camera != Camera.main) return;
                var resourceData = frameData.Get<UniversalResourceData>();
                if (!resourceData.activeColorTexture.IsValid() || !resourceData.activeDepthTexture.IsValid()) return;

                using (var builder = renderGraph.AddRasterRenderPass<PassData>("Pickup Outline", out _))
                {
                    builder.SetRenderAttachment(resourceData.activeColorTexture, 0, AccessFlags.Write);
                    builder.SetRenderAttachmentDepth(resourceData.activeDepthTexture, AccessFlags.Read);
                    builder.SetRenderFunc(static (PassData _, RasterGraphContext context) => PickupOutlines.Draw(context.cmd));
                }
            }
        }

        Pass pass;

        public override void Create()
        {
            pass = new Pass { renderPassEvent = RenderPassEvent.AfterRenderingOpaques };
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (PickupOutlines.Targets.Count > 0) renderer.EnqueuePass(pass);
        }
    }
}
