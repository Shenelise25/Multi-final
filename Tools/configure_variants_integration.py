from pathlib import Path
p=Path('Assets/Editor/FinalHomeworkIntegration.cs');s=p.read_text()
s=s.replace('take.loopTime = name == "walk" || name == "run" || name == "crouch_walk";', 'take.loopTime = new[] { "idle", "attack_idle", "walk", "run", "crouch_idle", "crouch_walk", "climb", "swim_idle", "swim" }.Contains(name);')
s=s.replace('player.jumpAnticipation = 0.2f;', 'player.jumpAnticipation = 0.15f;')
s=s.replace('player.dashAnticipation = 0.25f;','player.dashAnticipation = 0.15f;')
s=s.replace('player.dashDuration = 0.3f;', 'player.dashDuration = 0.25f;')
s=s.replace('player.dashRecovery = Mathf.Max(0.3f, Clips["dash"].length - 0.55f);','player.dashRecovery = 0.35f;\n            player.taunt1Duration = Clips["victory"].length;\n            player.taunt2Duration = Clips["taunt_victory"].length;\n            player.ladderExitDuration = Clips["climb_end"].length;')
s=s.replace('            RemoveTestArea();','            CreateDistantPracticeArea();')
s=s.replace('            if (state.name == "dash") state.speed = 1f;\n            if (state.name == "jump" || state.name == "death" || state.name == "Punch1" || state.name == "Punch2") state.speed = 1f;', '            state.speed = 1f;')
a=s.index('        string key = clip.name.ToLowerInvariant();');b=s.index('    static void Validate(',a)
s=s[:a]+'''        string key = clip.name.ToLowerInvariant();
        if (key.StartsWith("a_")) key = key.Substring(2);
        if (key == "crouch") key = "crouch_walk";
        if (!Clips.TryGetValue(key, out var replacement))
            throw new Exception("Missing original Blender variant for " + clip.name);
        Report.Add("BOUND " + clip.name + " -> original V2 " + key);
        return replacement;
    }

    static GameObject Box(string name, Vector3 position, Vector3 size, Transform parent, string materialName, Color color)
    {
        var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        box.name = name;
        box.transform.SetParent(parent);
        box.transform.position = position;
        box.transform.localScale = size;
        const string folder = "Assets/Art/Materials/PracticeArea";
        Directory.CreateDirectory(folder);
        string path = folder + "/" + materialName + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null || !shader.isSupported) throw new Exception("URP practice-area shader unavailable");
            mat = new Material(shader) { color = color };
            AssetDatabase.CreateAsset(mat, path);
        }
        box.GetComponent<Renderer>().sharedMaterial = mat;
        return box;
    }

    static void CreateDistantPracticeArea()
    {
        foreach (string oldName in new[] { "Final Homework Test Area", "Distant Practice Area" })
        {
            var old = GameObject.Find(oldName);
            if (old != null) UnityEngine.Object.DestroyImmediate(old);
        }
        var root = new GameObject("Distant Practice Area").transform;
        Color deck = new Color(0.24f, 0.28f, 0.31f);
        Color blue = new Color(0.12f, 0.36f, 0.50f);
        Color orange = new Color(0.94f, 0.52f, 0.12f);
        Box("Practice Deck", new Vector3(24, -0.15f, 10), new Vector3(12, 0.3f, 10), root, "Deck", deck);
        Vector3 bridgeStart = new Vector3(7, 0, 2);
        Vector3 bridgeEnd = new Vector3(19, 0, 8);
        Vector3 bridgeDirection = bridgeEnd - bridgeStart;
        var bridge = Box("Access Boardwalk", (bridgeStart + bridgeEnd) * 0.5f - Vector3.up * 0.15f,
            new Vector3(2.4f, 0.3f, bridgeDirection.magnitude + 1f), root, "Deck", deck);
        bridge.transform.rotation = Quaternion.LookRotation(bridgeDirection);
        Box("Tunnel Left", new Vector3(20.5f, 0.8f, 11), new Vector3(0.3f, 1.6f, 4), root, "Tunnel", blue);
        Box("Tunnel Right", new Vector3(22.5f, 0.8f, 11), new Vector3(0.3f, 1.6f, 4), root, "Tunnel", blue);
        Box("Tunnel Ceiling - C", new Vector3(21.5f, 1.5f, 11), new Vector3(2.3f, 0.4f, 4), root, "Tunnel", blue);
        for (int i = 0; i < 2; i++)
        {
            var dummy = new GameObject("Training Dummy " + (i+1)).transform;
            dummy.SetParent(root);
            dummy.position = new Vector3(25.5f + i*2.5f, 0, 12);
            Box("Body Hitbox", dummy.position + Vector3.up, new Vector3(0.65f, 1.2f, 0.45f), dummy, "Dummy", orange);
            Box("Head Hitbox", dummy.position + Vector3.up*1.8f, Vector3.one*0.5f, dummy, "Dummy", orange);
            Box("Base", dummy.position + Vector3.up*0.1f, new Vector3(1, 0.2f, 0.8f), dummy, "Tunnel", blue);
            var label = new GameObject("Hit Counter").AddComponent<TextMesh>();
            label.transform.SetParent(dummy);
            label.transform.position = dummy.position + new Vector3(0, 2.2f, -0.3f);
            label.text = "HIT 0";
            label.characterSize = 0.035f;
            label.fontSize = 36;
            label.anchor = TextAnchor.MiddleCenter;
            dummy.gameObject.AddComponent<TrainingDummy>();
        }
        Report.Add("SCENE practice deck at (24,0,10), access boardwalk, crouch tunnel and two dummies; no extra ladder or elevated platform");
    }

'''+s[b:]
s=s.replace('if (GameObject.Find("Final Homework Test Area") != null) throw new Exception("Test area still present");\n        Report.Add("PASS camera input reference, eight custom clip bindings, temporary test area removed");','''if (Clips.Count != 18) throw new Exception("Expected 18 authored variants");
        if (ac.animationClips.Any(c => !AssetDatabase.GetAssetPath(c).StartsWith(Root)))
            throw new Exception("Teacher animation still bound to Animator");
        var practice = GameObject.Find("Distant Practice Area");
        if (practice == null || practice.GetComponentsInChildren<Ladder>().Length != 0)
            throw new Exception("Practice area missing or contains an extra ladder");
        if (practice.GetComponentsInChildren<TrainingDummy>().Length != 2)
            throw new Exception("Expected two distant practice dummies");
        foreach (var renderer in practice.GetComponentsInChildren<MeshRenderer>())
            foreach (var mat in renderer.sharedMaterials)
                if (mat == null || mat.shader == null || !mat.shader.isSupported)
                    throw new Exception("Practice material missing or unsupported");
        Report.Add("PASS all 18 controller motions are custom Blender variants; distant practice area has tunnel and two dummies, no ladder");''')
p.write_text(s)
