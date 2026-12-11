from pathlib import Path
p=Path('Tools/retarget_export.py');s=p.read_text();s=s.replace('   p.matrix=d @ p.bone.matrix_local\n   bpy.context.view_layer.update()', '''   p.matrix=d @ p.bone.matrix_local
   # Retarget orientation, but keep the template arm joints anchored to their parents.
   # Applying each source world-space delta to a differently proportioned rest skeleton
   # introduces nonzero local translations and visibly disconnects elbows and wrists.
   if p.name.split('.')[0] in {'shoulder','arm1','arm2','hand','fingers','thumb'}:
    p.location=(0,0,0)
   bpy.context.view_layer.update()''')
p.write_text(s)
p=Path('Assets/Editor/FinalHomeworkIntegration.cs');s=p.read_text().replace('            CreateArea();','            RemoveTestArea();')
a=s.index('    static GameObject Cube(');b=s.index('    static void Validate(',a)
s=s[:a]+'''    static void RemoveTestArea()
    {
        var area = GameObject.Find("Final Homework Test Area");
        if (area != null) UnityEngine.Object.DestroyImmediate(area);
        Report.Add("SCENE removed temporary test area: ground, tunnel, dummies and platform ladder");
    }

'''+s[b:]
s=s.replace('if (UnityEngine.Object.FindObjectsByType<TrainingDummy>(FindObjectsSortMode.None).Length != 2) throw new Exception("Dummy count mismatch");\n        Report.Add("PASS camera input reference, eight custom clip bindings, two training dummies");','if (GameObject.Find("Final Homework Test Area") != null) throw new Exception("Test area still present");\n        Report.Add("PASS camera input reference, eight custom clip bindings, temporary test area removed");')
p.write_text(s)
p=Path('Assets/Editor/FinalHomeworkChecks.cs');s=p.read_text();s=s.replace('p.transform.position = new Vector3(4.5f, 0.05f, 5);','''p.transform.position = new Vector3(50f, 10f, 50f);
            var ceilingFixture = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ceilingFixture.name = "Temporary Ceiling Check";
            ceilingFixture.transform.position = new Vector3(50f, 11.5f, 50f);
            ceilingFixture.transform.localScale = new Vector3(2.3f, 0.4f, 4f);''')
s=s.replace('var dummy = UnityEngine.Object.FindFirstObjectByType<TrainingDummy>();','var dummyFixture = new GameObject("Temporary Dummy Check");\n            var dummy = dummyFixture.AddComponent<TrainingDummy>();')
s=s.replace('.First(l => l.name.StartsWith("Accessible"))','.First(l => l.IsValid)')
s=s.replace('            input.enabled = true;','''            input.enabled = true;
            UnityEngine.Object.DestroyImmediate(ceilingFixture);
            UnityEngine.Object.DestroyImmediate(dummyFixture);''')
s=s.replace('"walk", "attack_punch_01", "crouch_walk", "death"','"walk", "attack_punch_01", "attack_punch_02", "jump", "crouch_walk", "death"')
# Check actual elbow/wrist continuity on every frame of the reported problem clips.
s=s.replace('                results.Add("PASS sample 5 poses, finite transforms and baked scale curves: " + clip.name);','''                if (clip.name == "jump" || clip.name.StartsWith("attack_punch"))
                {
                    float worstGap = 0f;
                    for (int frame = 0; frame <= Mathf.CeilToInt(clip.length * clip.frameRate); frame++)
                    {
                        clip.SampleAnimation(p.animator.gameObject, Mathf.Min(clip.length, frame / clip.frameRate));
                        foreach (var joint in p.animator.GetComponentsInChildren<Transform>().Where(t =>
                                     t.name.StartsWith("arm1.") || t.name.StartsWith("arm2.") || t.name.StartsWith("hand.")))
                        {
                            // A connected bone's local position is its rest offset; compare to the original saved model.
                            string pathToJoint = AnimationUtility.CalculateTransformPath(joint, p.animator.transform);
                            var restJoint = original.animator.transform.Find(pathToJoint);
                            float gap = Vector3.Distance(joint.localPosition, restJoint.localPosition);
                            worstGap = Mathf.Max(worstGap, gap);
                        }
                    }
                    Require(worstGap < 0.001f, "Arm joint offsets changed: " + clip.name + " gap=" + worstGap);
                    results.Add("PASS every-frame arm joint continuity: " + clip.name + " maxLocalGap=" + worstGap);
                }
                results.Add("PASS sample 5 poses, finite transforms and baked scale curves: " + clip.name);''')
p.write_text(s)
