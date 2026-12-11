from pathlib import Path
p=Path('Assets/Scripts/ThirdPersonController.cs'); s=p.read_text(encoding='utf-8-sig')
s=s.replace('public float crouchSpeed = 1.5f;', '''public float crouchSpeed = 1.5f;
    public float crouchHeight = 1.0f;
    public LayerMask ceilingLayers = ~0;
    private float standingHeight;
    private Vector3 standingCenter;
    private bool attackHitApplied;''')
s=s.replace('controller = GetComponent<CharacterController>();','''controller = GetComponent<CharacterController>();
        standingHeight = controller.height;
        standingCenter = controller.center;
        if (cameraInputController == null)
            cameraInputController = FindFirstObjectByType<Unity.Cinemachine.CinemachineInputAxisController>();''',1)
s=s.replace('isCrouching = !isCrouching;\n            crouchToggled = true;', '''if (!isCrouching || CanStand())
            {
                SetCrouch(!isCrouching);
                crouchToggled = true;
            }''')
# SetCrouch keeps feet fixed and checks only the additional upper capsule volume.
pos=s.index('    private Vector2 GetMovementInput')
s=s[:pos]+'''    public bool CanStand()
    {
        Vector3 scale = transform.lossyScale;
        float radius = controller.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
        float bottom = standingCenter.y - standingHeight * 0.5f;
        float currentTop = bottom + controller.height;
        float fullTop = bottom + standingHeight;
        Vector3 lower = transform.TransformPoint(new Vector3(standingCenter.x,
            currentTop - controller.radius + 0.02f, standingCenter.z));
        Vector3 upper = transform.TransformPoint(new Vector3(standingCenter.x,
            fullTop - controller.radius, standingCenter.z));
        foreach (Collider hit in Physics.OverlapCapsule(lower, upper, radius * 0.95f,
                     ceilingLayers, QueryTriggerInteraction.Ignore))
        {
            if (hit != controller && !hit.transform.IsChildOf(transform)) return false;
        }
        return true;
    }

    private void SetCrouch(bool value)
    {
        isCrouching = value;
        controller.height = value ? Mathf.Max(crouchHeight, controller.radius * 2f) : standingHeight;
        controller.center = standingCenter + Vector3.up * ((controller.height - standingHeight) * 0.5f);
    }

    private void ApplyAttackHit()
    {
        if (attackHitApplied || animator == null) return;
        var state = animator.GetCurrentAnimatorStateInfo(0);
        bool matching = (actionState == ActionState.Punch1 && state.IsName("Punch1")) ||
                        (actionState == ActionState.Punch2 && state.IsName("Punch2")) ||
                        (actionState == ActionState.Kicking && state.IsName("Kick"));
        if (!matching || state.normalizedTime < 0.25f || state.normalizedTime > 0.7f) return;
        attackHitApplied = true;
        var victims = new System.Collections.Generic.HashSet<TrainingDummy>();
        foreach (var hit in Physics.OverlapSphere(transform.position + Vector3.up + transform.forward * 0.9f,
                     0.85f, ~0, QueryTriggerInteraction.Collide))
        {
            var dummy = hit.GetComponentInParent<TrainingDummy>();
            if (dummy != null && victims.Add(dummy)) dummy.ReceiveHit(actionState == ActionState.Kicking ? 30 : 20);
        }
    }

'''+s[pos:]
s=s.replace('HandleCursor();\n        HandleMovement(keyboard, mouse, cursorWasLocked);','HandleCursor();\n        HandleMovement(keyboard, mouse, cursorWasLocked);\n        if (IsAttacking) ApplyAttackHit();')
s=s.replace('actionState = newState;','actionState = newState;\n        attackHitApplied = false;',1)
p.write_text(s,encoding='utf-8')
