from pathlib import Path
p=Path('Assets/Editor/FinalHomeworkChecks.cs');s=p.read_text()
s=s.replace('if (clip.name == "jump" || clip.name.StartsWith("attack_punch"))','if (true)')
s=s.replace('foreach (string name in new[] { "walk", "attack_punch_01", "attack_punch_02", "jump", "crouch_walk", "death" })','foreach (string name in Directory.GetFiles("Assets/Animations/Custom", "*.fbx").Select(Path.GetFileNameWithoutExtension).OrderBy(n => n))')
s=s.replace('clip.SampleAnimation(p.animator.gameObject, clip.length * 0.4f);','''float previewPhase = name == "death" ? 0.92f : name == "idle" ? 0.25f : name == "swim" ? 0.25f : 0.48f;
                clip.SampleAnimation(p.animator.gameObject, clip.length * previewPhase);''')
needle='            p.transform.position = Vector3.zero;'
extra='''            // All Animator motions must differ in pose from the teacher clips, not only in their file names.
            var teacherClips = AssetDatabase.FindAssets("t:Model", new[] { "Assets/Art/Character/Jake/Models" })
                .Select(AssetDatabase.GUIDToAssetPath).SelectMany(AssetDatabase.LoadAllAssetsAtPath)
                .OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview")).ToArray();
            var bones = p.animator.GetComponentsInChildren<Transform>();
            foreach (string file in Directory.GetFiles("Assets/Animations/Custom", "*.fbx"))
            {
                var custom = AssetDatabase.LoadAllAssetsAtPath(file).OfType<AnimationClip>().First(c => !c.name.StartsWith("__preview"));
                var references = teacherClips.Where(c => c.name == custom.name).ToArray();
                Require(references.Length > 0, "No teacher reference for " + custom.name);
                foreach (var teacher in references)
                {
                    int changed = 0;
                    foreach (float phase in new[] { 0f, 0.2f, 0.4f, 0.65f, 0.9f })
                    {
                        teacher.SampleAnimation(p.animator.gameObject, teacher.length*phase);
                        var rotations = bones.Select(t => t.localRotation).ToArray();
                        var positions = bones.Select(t => t.localPosition).ToArray();
                        custom.SampleAnimation(p.animator.gameObject, custom.length*phase);
                        for (int i = 0; i < bones.Length; i++)
                            if (Quaternion.Angle(rotations[i], bones[i].localRotation) > 2f || Vector3.Distance(positions[i], bones[i].localPosition) > 0.01f) changed++;
                    }
                    Require(changed >= 10, "Variant too similar to teacher: " + custom.name);
                }
                var importer = (ModelImporter)AssetImporter.GetAtPath(file);
                if (importer.clipAnimations.Any(c => c.loopTime))
                {
                    custom.SampleAnimation(p.animator.gameObject, 0);
                    var startPositions = bones.Select(t => t.localPosition).ToArray();
                    var startRotations = bones.Select(t => t.localRotation).ToArray();
                    custom.SampleAnimation(p.animator.gameObject, custom.length);
                    for (int i = 0; i < bones.Length; i++)
                    {
                        Require(Vector3.Distance(startPositions[i], bones[i].localPosition) < 0.001f, "Loop position seam: " + custom.name);
                        Require(Quaternion.Angle(startRotations[i], bones[i].localRotation) < 0.2f, "Loop rotation seam: " + custom.name);
                    }
                    results.Add("PASS seamless loop " + custom.name);
                }
                results.Add("PASS authored poses differ from every teacher reference: " + custom.name);
            }
            var practice = GameObject.Find("Distant Practice Area");
            Require(practice != null, "Distant practice area missing");
            Require(practice.GetComponentsInChildren<Ladder>().Length == 0, "Extra ladder still present");
            Require(practice.GetComponentsInChildren<TrainingDummy>().Length == 2, "Expected two dummies");
            Require(practice.transform.Find("Practice Deck").position.x >= 24, "Practice area too near the starting island");
            Physics.SyncTransforms();
            for (int i = 0; i <= 20; i++)
            {
                Vector3 step = Vector3.Lerp(new Vector3(7, 3, 2), new Vector3(19, 3, 8), i/20f);
                Require(Physics.Raycast(step, Vector3.down, 3.2f, ~0, QueryTriggerInteraction.Ignore), "Gap in access boardwalk");
            }
            results.Add("PASS distant tunnel and two dummies; no extra ladder; continuous access boardwalk");
'''
s=s.replace(needle,extra+needle)
p.write_text(s)
