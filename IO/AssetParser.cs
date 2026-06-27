using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using SEModelBatchExporter.Core;

namespace SEModelBatchExporter.IO
{
    public static class AssetParser
    {
        public static SEModel LoadModel(string path)
        {
            var model = new SEModel();
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            using (var br = new BinaryReader(fs))
            {
                br.ReadBytes(7);
                br.ReadInt16();

                br.ReadInt16();
                br.ReadByte();
                byte bonePresence = br.ReadByte();
                byte meshPresence = br.ReadByte();

                uint boneCount = br.ReadUInt32();
                uint meshCount = br.ReadUInt32();
                uint matCount = br.ReadUInt32();
                br.ReadBytes(3);

                var boneNames = new List<string>();
                for (int i = 0; i < boneCount; i++)
                    boneNames.Add(ReadNullTerminatedString(br));

                for (int i = 0; i < boneCount; i++)
                {
                    var bone = new Bone { Name = boneNames[i] };
                    br.ReadByte();
                    bone.ParentIndex = br.ReadInt32();

                    if ((bonePresence & 1) != 0) br.ReadBytes(28);
                    if ((bonePresence & 2) != 0)
                    {
                        bone.LocalPosition = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
                        bone.LocalRotation = new Quaternion(br.ReadSingle(), br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
                    }
                    if ((bonePresence & 4) != 0)
                        bone.Scale = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());

                    model.Bones.Add(bone);
                }

                for (int m = 0; m < meshCount; m++)
                {
                    var mesh = new Mesh();
                    br.ReadByte();
                    byte uvCount = br.ReadByte();
                    byte maxInfluence = br.ReadByte();
                    uint vertCount = br.ReadUInt32();
                    uint faceCount = br.ReadUInt32();

                    for (uint v = 0; v < vertCount; v++)
                        mesh.Vertices.Add(new Vertex { Position = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle()) });

                    for (uint v = 0; v < vertCount; v++)
                    {
                        for (int uv = 0; uv < uvCount; uv++)
                        {
                            float u = br.ReadSingle();
                            float vCoord = 1.0f - br.ReadSingle();
                            if (uv == 0) mesh.Vertices[(int)v].UV = new Vector2(u, vCoord);
                        }
                    }

                    if ((meshPresence & 2) != 0)
                    {
                        for (uint v = 0; v < vertCount; v++)
                            mesh.Vertices[(int)v].Normal = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
                    }

                    if ((meshPresence & 4) != 0) br.ReadBytes((int)vertCount * 4);

                    for (uint v = 0; v < vertCount; v++)
                    {
                        var vertex = mesh.Vertices[(int)v];
                        for (int inf = 0; inf < maxInfluence; inf++)
                        {
                            int bIdx = (boneCount <= 0xFF) ? br.ReadByte() : (boneCount <= 0xFFFF) ? br.ReadUInt16() : (int)br.ReadUInt32();
                            float wVal = br.ReadSingle();
                            vertex.Weights.Add(new SkinWeight(bIdx, wVal));
                        }
                    }

                    for (uint f = 0; f < faceCount; f++)
                    {
                        int idx0 = (vertCount <= 0xFF) ? br.ReadByte() : (vertCount <= 0xFFFF) ? br.ReadUInt16() : (int)br.ReadUInt32();
                        int idx1 = (vertCount <= 0xFF) ? br.ReadByte() : (vertCount <= 0xFFFF) ? br.ReadUInt16() : (int)br.ReadUInt32();
                        int idx2 = (vertCount <= 0xFF) ? br.ReadByte() : (vertCount <= 0xFFFF) ? br.ReadUInt16() : (int)br.ReadUInt32();
                        mesh.Faces.Add(new Face(idx0, idx1, idx2));
                    }

                    if (uvCount > 0)
                    {
                        mesh.MaterialRefIndex = br.ReadInt32();
                        br.ReadBytes((uvCount - 1) * 4);
                    }

                    model.Meshes.Add(mesh);
                }

                for (int i = 0; i < matCount; i++)
                {
                    string matName = ReadNullTerminatedString(br);
                    bool isSimple = br.ReadBoolean();
                    if (isSimple)
                    {
                        ReadNullTerminatedString(br);
                        ReadNullTerminatedString(br);
                        ReadNullTerminatedString(br);
                    }
                    model.Materials.Add(matName);
                }
            }
            return model;
        }

        public static SEAnim LoadAnimation(string path)
        {
            var anim = new SEAnim { Name = Path.GetFileNameWithoutExtension(path) };
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            using (var br = new BinaryReader(fs))
            {
                br.ReadBytes(6);
                br.ReadInt16();

                short headerSize = br.ReadInt16();
                byte animType = br.ReadByte();
                byte animFlags = br.ReadByte();
                byte presence = br.ReadByte();
                byte property = br.ReadByte();
                br.ReadByte();
                br.ReadByte();

                anim.Framerate = br.ReadSingle();
                anim.FrameCount = br.ReadUInt32();
                uint boneCount = br.ReadUInt32();

                uint modifierCount = br.ReadByte();
                br.ReadByte();
                br.ReadByte();
                br.ReadByte();

                uint noteCount = br.ReadUInt32();

                var boneNames = new List<string>();
                for (int i = 0; i < boneCount; i++) boneNames.Add(ReadNullTerminatedString(br));

                int boneSize = (boneCount <= 0xFF) ? 1 : (boneCount <= 0xFFFF) ? 2 : 4;
                br.ReadBytes((int)modifierCount * (boneSize + 1));

                bool highPrec = (property & 1) != 0;
                int fSize = (anim.FrameCount <= 0xFF) ? 1 : (anim.FrameCount <= 0xFFFF) ? 2 : 4;

                for (int i = 0; i < boneCount; i++)
                {
                    var bAnim = new BoneAnim { Name = boneNames[i] };
                    br.ReadByte();

                    if ((presence & 1) != 0)
                    {
                        uint count = ReadVarInt(br, fSize);
                        for (uint k = 0; k < count; k++)
                        {
                            int f = (int)ReadVarInt(br, fSize);
                            bAnim.PosKeys.Add(new Keyframe<Vector3>(f, ReadVec3(br, highPrec)));
                        }
                    }
                    if ((presence & 2) != 0)
                    {
                        uint count = ReadVarInt(br, fSize);
                        for (uint k = 0; k < count; k++)
                        {
                            int f = (int)ReadVarInt(br, fSize);
                            float x = ReadPrecFloat(br, highPrec);
                            float y = ReadPrecFloat(br, highPrec);
                            float z = ReadPrecFloat(br, highPrec);
                            float w = ReadPrecFloat(br, highPrec);
                            bAnim.RotKeys.Add(new Keyframe<Quaternion>(f, new Quaternion(x, y, z, w)));
                        }
                    }
                    if ((presence & 4) != 0)
                    {
                        uint count = ReadVarInt(br, fSize);
                        for (uint k = 0; k < count; k++)
                        {
                            int f = (int)ReadVarInt(br, fSize);
                            bAnim.ScaleKeys.Add(new Keyframe<Vector3>(f, ReadVec3(br, highPrec)));
                        }
                    }
                    anim.Bones.Add(bAnim);
                }

                if ((presence & 64) != 0)
                {
                    for (int i = 0; i < noteCount; i++)
                    {
                        int f = (int)ReadVarInt(br, fSize);
                        anim.Notes.Add(new Note(f, ReadNullTerminatedString(br)));
                    }
                }
            }
            return anim;
        }

        private static string ReadNullTerminatedString(BinaryReader br)
        {
            var chars = new List<char>();
            char c;
            while ((c = (char)br.ReadByte()) != '\0') chars.Add(c);
            return new string(chars.ToArray());
        }

        private static uint ReadVarInt(BinaryReader br, int bytes) => bytes == 1 ? br.ReadByte() : bytes == 2 ? br.ReadUInt16() : br.ReadUInt32();
        private static float ReadPrecFloat(BinaryReader br, bool hp) => hp ? (float)br.ReadDouble() : br.ReadSingle();
        private static Vector3 ReadVec3(BinaryReader br, bool hp) => new Vector3(ReadPrecFloat(br, hp), ReadPrecFloat(br, hp), ReadPrecFloat(br, hp));
    }
}