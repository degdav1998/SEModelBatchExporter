using SEModelBatchExporter.Core;
using System.Numerics;

namespace SEModelBatchExporter.Processing
{
    public static class ArmatureMerger
    {
        public static List<MergedBone> Merge(List<SEModel> handsModels, List<SEModel> weaponModels)
        {
            var mergedBones = new List<MergedBone>();
            var addedBoneNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            // Step 1: Flatly append viewhands bones
            foreach (var model in handsModels)
            {
                int baseIndex = mergedBones.Count;
                foreach (var b in model.Bones)
                {
                    if (addedBoneNames.Contains(b.Name)) continue;

                    mergedBones.Add(new MergedBone
                    {
                        Name = b.Name,
                        ParentIndex = b.ParentIndex == -1 ? -1 : b.ParentIndex + baseIndex,
                        LocalPosition = b.LocalPosition,
                        LocalRotation = b.LocalRotation,
                        Scale = b.Scale
                    });
                    addedBoneNames.Add(b.Name);
                }
            }

            // Find target attachment node hook inside hands skeleton
            int weaponTagHookIndex = mergedBones.FindIndex(b =>
                b.Name.Equals("tag_weapon", StringComparison.OrdinalIgnoreCase) ||
                b.Name.Equals("weapon_tag", StringComparison.OrdinalIgnoreCase));

            // Step 2: Append weapon bones and intercept the root point
            foreach (var model in weaponModels)
            {
                int baseIndex = mergedBones.Count;
                foreach (var b in model.Bones)
                {
                    if (addedBoneNames.Contains(b.Name)) continue;

                    int resolvedParent = b.ParentIndex == -1 ? -1 : b.ParentIndex + baseIndex;

                    // Enforce structural override: Clamp j_gun transformation variables straight onto tag_weapon
                    if ((b.Name.Equals("j_gun", StringComparison.OrdinalIgnoreCase) || b.ParentIndex == -1) && weaponTagHookIndex != -1)
                    {
                        mergedBones.Add(new MergedBone
                        {
                            Name = b.Name,
                            ParentIndex = weaponTagHookIndex,
                            LocalPosition = Vector3.Zero,
                            LocalRotation = Quaternion.Identity,
                            Scale = Vector3.One
                        });
                        addedBoneNames.Add(b.Name);
                        continue;
                    }

                    mergedBones.Add(new MergedBone
                    {
                        Name = b.Name,
                        ParentIndex = resolvedParent,
                        LocalPosition = b.LocalPosition,
                        LocalRotation = b.LocalRotation,
                        Scale = b.Scale
                    });
                    addedBoneNames.Add(b.Name);
                }
            }

            return mergedBones;
        }
    }
}