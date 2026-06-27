using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using SharpGLTF.Schema2;
using SharpGLTF.Scenes;
using SharpGLTF.Transforms;
using SharpGLTF.Geometry;
using SharpGLTF.Geometry.VertexTypes;
using SharpGLTF.Materials;
using SEModelBatchExporter.Core;

namespace SEModelBatchExporter.IO
{
    public static class GLBExporter
    {
        public static void Export(List<SEModel> hands, List<SEModel> weapons, List<MergedBone> armature,
                                  List<SEAnim> animations, string handsDir, string weaponDir, string outputPath)
        {
            var scene = new SceneBuilder();
            var boneNodes = new NodeBuilder[armature.Count];
            for (int i = 0; i < armature.Count; i++)
            {
                boneNodes[i] = new NodeBuilder(armature[i].Name);

                Vector3 safeScale = armature[i].Scale;
                if (safeScale.X == 0) safeScale.X = 0.001f;
                if (safeScale.Y == 0) safeScale.Y = 0.001f;
                if (safeScale.Z == 0) safeScale.Z = 0.001f;

                boneNodes[i].LocalTransform = new AffineTransform(safeScale, armature[i].LocalRotation, armature[i].LocalPosition);
            }

            for (int i = 0; i < armature.Count; i++)
            {
                if (armature[i].ParentIndex != -1)
                    boneNodes[armature[i].ParentIndex].AddNode(boneNodes[i]);
                else
                    scene.AddNode(boneNodes[i]);
            }

            Matrix4x4 tagWeaponWorldMatrix = Matrix4x4.Identity;
            foreach (var hModel in hands)
            {
                int idx = hModel.Bones.FindIndex(b => b.Name.Equals("tag_weapon", StringComparison.OrdinalIgnoreCase) || b.Name.Equals("weapon_tag", StringComparison.OrdinalIgnoreCase));
                if (idx != -1)
                {
                    tagWeaponWorldMatrix = ComputeModelBoneWorldMatrix(hModel, idx);
                    break;
                }
            }

            foreach (var hModel in hands)
            {
                AddMeshesToScene(scene, hModel, boneNodes, armature, handsDir, isWeapon: false, Matrix4x4.Identity);
            }
            foreach (var wModel in weapons)
            {
                AddMeshesToScene(scene, wModel, boneNodes, armature, weaponDir, isWeapon: true, tagWeaponWorldMatrix);
            }

            var gltfContainer = scene.ToGltf2();
            BuildGltfAnimations(gltfContainer, armature, animations);

            gltfContainer.SaveGLB(outputPath);
        }

        private static Matrix4x4 ComputeModelBoneWorldMatrix(SEModel model, int boneIndex)
        {
            if (boneIndex < 0 || boneIndex >= model.Bones.Count) return Matrix4x4.Identity;
            var bone = model.Bones[boneIndex];

            Matrix4x4 localMat = Matrix4x4.CreateScale(bone.Scale) *
                                 Matrix4x4.CreateFromQuaternion(bone.LocalRotation) *
                                 Matrix4x4.CreateTranslation(bone.LocalPosition);

            if (bone.ParentIndex == -1) return localMat;
            return localMat * ComputeModelBoneWorldMatrix(model, bone.ParentIndex);
        }

        private static void AddMeshesToScene(SceneBuilder scene, SEModel model, NodeBuilder[] joints, List<MergedBone> globalArmature, string assetBaseDir, bool isWeapon, Matrix4x4 weaponTransform)
        {
            int[] localToGlobalBoneMap = new int[model.Bones.Count];
            for (int i = 0; i < model.Bones.Count; i++)
            {
                string boneName = model.Bones[i].Name;
                int globalIdx = globalArmature.FindIndex(b => b.Name.Equals(boneName, StringComparison.OrdinalIgnoreCase));
                localToGlobalBoneMap[i] = (globalIdx != -1) ? globalIdx : 0;
            }

            foreach (var seMesh in model.Meshes)
            {
                var meshBuilder = new MeshBuilder<VertexPositionNormalTangent, VertexTexture1, VertexJoints4>("geometry");

                string materialName = "default_surface";
                if (seMesh.MaterialRefIndex >= 0 && seMesh.MaterialRefIndex < model.Materials.Count)
                {
                    materialName = model.Materials[seMesh.MaterialRefIndex];
                }

                var matBuilder = ResolvePBRMaterial(assetBaseDir, materialName);
                var primitive = meshBuilder.UsePrimitive(matBuilder);

                Vector3[] accumulatedTangents = new Vector3[seMesh.Vertices.Count];
                foreach (var face in seMesh.Faces)
                {
                    Vector3 p0 = seMesh.Vertices[face.Index0].Position;
                    Vector3 p1 = seMesh.Vertices[face.Index2].Position;
                    Vector3 p2 = seMesh.Vertices[face.Index1].Position;

                    if (isWeapon)
                    {
                        p0 = Vector3.Transform(p0, weaponTransform);
                        p1 = Vector3.Transform(p1, weaponTransform);
                        p2 = Vector3.Transform(p2, weaponTransform);
                    }

                    Vector2 uv0 = seMesh.Vertices[face.Index0].UV;
                    Vector2 uv1 = seMesh.Vertices[face.Index2].UV;
                    Vector2 uv2 = seMesh.Vertices[face.Index1].UV;

                    Vector3 edge1 = p1 - p0;
                    Vector3 edge2 = p2 - p0;
                    Vector2 deltaUV1 = uv1 - uv0;
                    Vector2 deltaUV2 = uv2 - uv0;

                    float r = (deltaUV1.X * deltaUV2.Y - deltaUV2.X * deltaUV1.Y);
                    float denom = Math.Abs(r) > 0.000001f ? 1.0f / r : 1.0f;
                    Vector3 tangent = (edge1 * deltaUV2.Y - edge2 * deltaUV1.Y) * denom;

                    accumulatedTangents[face.Index0] += tangent;
                    accumulatedTangents[face.Index2] += tangent;
                    accumulatedTangents[face.Index1] += tangent;
                }

                foreach (var face in seMesh.Faces)
                {
                    var vert0 = seMesh.Vertices[face.Index0];
                    var vert1 = seMesh.Vertices[face.Index2];
                    var vert2 = seMesh.Vertices[face.Index1];

                    Vector3 pos0 = vert0.Position;
                    Vector3 pos1 = vert1.Position;
                    Vector3 pos2 = vert2.Position;

                    Vector3 norm0 = vert0.Normal;
                    Vector3 norm1 = vert1.Normal;
                    Vector3 norm2 = vert2.Normal;

                    if (isWeapon)
                    {
                        pos0 = Vector3.Transform(pos0, weaponTransform);
                        pos1 = Vector3.Transform(pos1, weaponTransform);
                        pos2 = Vector3.Transform(pos2, weaponTransform);

                        norm0 = Vector3.Normalize(Vector3.TransformNormal(norm0, weaponTransform));
                        norm1 = Vector3.Normalize(Vector3.TransformNormal(norm1, weaponTransform));
                        norm2 = Vector3.Normalize(Vector3.TransformNormal(norm2, weaponTransform));
                    }

                    var v0 = CreateVertex(pos0, norm0, vert0.UV, vert0.Weights, localToGlobalBoneMap, accumulatedTangents[face.Index0]);
                    var v1 = CreateVertex(pos1, norm1, vert1.UV, vert1.Weights, localToGlobalBoneMap, accumulatedTangents[face.Index2]);
                    var v2 = CreateVertex(pos2, norm2, vert2.UV, vert2.Weights, localToGlobalBoneMap, accumulatedTangents[face.Index1]);

                    primitive.AddTriangle(v0, v1, v2);
                }

                scene.AddSkinnedMesh(meshBuilder, Matrix4x4.Identity, joints);
            }
        }

        private static MaterialBuilder ResolvePBRMaterial(string baseDir, string materialName)
        {
            var mat = new MaterialBuilder(materialName)
                .WithDoubleSide(true)
                .WithMetallicRoughnessShader();

            string imagesBaseDir = Path.Combine(baseDir, "_images");
            if (!Directory.Exists(imagesBaseDir)) return mat;

            string imagesFolder = Path.Combine(imagesBaseDir, materialName);

            if (!Directory.Exists(imagesFolder))
            {
                string? matchingDir = Directory.GetDirectories(imagesBaseDir)
                    .FirstOrDefault(d => Path.GetFileName(d).Equals(materialName, StringComparison.OrdinalIgnoreCase));

                if (matchingDir != null) imagesFolder = matchingDir;
            }

            if (!Directory.Exists(imagesFolder)) return mat;

            string? colorFile = Directory.GetFiles(imagesFolder, "*col*.png").FirstOrDefault() ??
                               Directory.GetFiles(imagesFolder, "*color*.png").FirstOrDefault();
            if (colorFile != null) mat.WithChannelImage(KnownChannel.BaseColor, colorFile);

            string? normalFile = Directory.GetFiles(imagesFolder, "*nml*.png").FirstOrDefault() ??
                                Directory.GetFiles(imagesFolder, "*normal*.png").FirstOrDefault();
            if (normalFile != null) mat.WithChannelImage(KnownChannel.Normal, normalFile);

            return mat;
        }

        private static System.ValueTuple<VertexPositionNormalTangent, VertexTexture1, VertexJoints4> CreateVertex(Vector3 position, Vector3 normal, Vector2 uv, List<SkinWeight> weights, int[] boneMap, Vector3 computedTangent)
        {
            Vector3 norm = Vector3.Normalize(normal);
            Vector3 tangentSpace = computedTangent - norm * Vector3.Dot(norm, computedTangent);
            if (tangentSpace == Vector3.Zero) tangentSpace = Vector3.UnitX;
            Vector3 finalTangent = Vector3.Normalize(tangentSpace);

            var vp = new VertexPositionNormalTangent(position, norm, new Vector4(finalTangent, 1.0f));
            var vt = new VertexTexture1(uv);

            var bonesList = new List<(int id, float weight)>();
            foreach (var w in weights)
            {
                if (w.WeightValue > 0.0f && w.BoneIndex < boneMap.Length)
                    bonesList.Add((boneMap[w.BoneIndex], w.WeightValue));
            }

            while (bonesList.Count < 4) bonesList.Add((0, 0f));

            var vj = new VertexJoints4(
                (bonesList[0].id, bonesList[0].weight),
                (bonesList[1].id, bonesList[1].weight),
                (bonesList[2].id, bonesList[2].weight),
                (bonesList[3].id, bonesList[3].weight)
            );

            return (vp, vt, vj);
        }

        private static void BuildGltfAnimations(ModelRoot gltfRoot, List<MergedBone> armature, List<SEAnim> animations)
        {
            foreach (var animData in animations)
            {
                Animation? gltfAnim = null;
                float invFps = 1.0f / animData.Framerate;

                foreach (var animBone in animData.Bones)
                {
                    if (animBone.Name.Equals("j_gun", StringComparison.OrdinalIgnoreCase)) continue;

                    int targetJointIdx = armature.FindIndex(b => b.Name.Equals(animBone.Name, StringComparison.OrdinalIgnoreCase));
                    if (targetJointIdx == -1) continue;

                    Node? targetNode = gltfRoot.LogicalNodes.FirstOrDefault(n => n.Name == armature[targetJointIdx].Name);
                    if (targetNode == null) continue;

                    if (animBone.PosKeys != null && animBone.PosKeys.Any())
                    {
                        var tCurve = new Dictionary<float, Vector3>();
                        foreach (var key in animBone.PosKeys) tCurve[key.Frame * invFps] = key.Value;
                        if (tCurve.Count > 0)
                        {
                            if (gltfAnim == null) gltfAnim = gltfRoot.CreateAnimation(animData.Name);
                            gltfAnim.CreateTranslationChannel(targetNode, tCurve, true);
                        }
                    }

                    if (animBone.RotKeys != null && animBone.RotKeys.Any())
                    {
                        var rCurve = new Dictionary<float, Quaternion>();
                        foreach (var key in animBone.RotKeys) rCurve[key.Frame * invFps] = key.Value;
                        if (rCurve.Count > 0)
                        {
                            if (gltfAnim == null) gltfAnim = gltfRoot.CreateAnimation(animData.Name);
                            gltfAnim.CreateRotationChannel(targetNode, rCurve, true);
                        }
                    }

                    if (animBone.ScaleKeys != null && animBone.ScaleKeys.Any())
                    {
                        var sCurve = new Dictionary<float, Vector3>();
                        foreach (var key in animBone.ScaleKeys) sCurve[key.Frame * invFps] = key.Value;
                        if (sCurve.Count > 0)
                        {
                            if (gltfAnim == null) gltfAnim = gltfRoot.CreateAnimation(animData.Name);
                            gltfAnim.CreateScaleChannel(targetNode, sCurve, true);
                        }
                    }
                }
            }
        }
    }
}