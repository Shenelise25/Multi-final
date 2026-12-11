
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class ThirdPersonController : MonoBehaviour
{
    [Header("References")]
    public Transform cameraTransform;
    public Animator animator;

    [Header("Movement")]
    public float walkSpeed = 2f;
    public float runSpeed = 4f;
    public float acceleration = 12f;
    public float rotationSpeed = 12f;
    public float animationDamping = 0.1f;

    [Header("Crouch")]
    public float crouchSpeed = 1.5f;
    public float crouchHeight = 1.0f;
    public LayerMask ceilingLayers = ~0;
    private float standingHeight;
    private Vector3 standingCenter;
    private bool attackHitApplied;

    [Header("Dash")]
    public float dashAnticipation = 0.25f;
    public float dashSpeed = 12f;
    public float dashDuration = 0.3f;
    public float dashRecovery = 0.3f;
    public float dashCooldown = 0.5f;

    [Header("Jump")]
    public float jumpAnticipation = 0.2f;
    public float jumpHeight = 1.2f;
    public float gravity = -20f;
    public float jumpRecovery = 0.1f;

    [Header("Climbing")]
    public float climbSpeed = 1.5f;
    public float climbAnimationSpeed = 1f;
    public float ladderDetectionDistance = 1.2f;
    public float ladderMountSpeed = 5f;
    public float ladderRotationSpeed = 15f;
    public LayerMask ladderLayers = ~0;

    [Header("Ladder Exit")]
    public float ladderExitDuration = 1.5f;
    public float ladderExitDelay = 0.15f;
    public float ladderExitLiftDuration = 0.5f;
    public float ladderExitForwardDuration = 0.5f;
    public float ladderExitSettleDuration = 0.15f;

    [Header("Swimming")]
    public float swimSpeed = 2.5f;
    public float swimAcceleration = 8f;
    public float swimRotationSpeed = 8f;
    public float swimFloatDepth = 0.2f;
    public float buoyancySpeed = 5f;
    public float swimEntryDepth = 0.8f;
    public float swimExitDepth = 0.2f;

    public LayerMask waterLayers;
    public LayerMask swimGroundLayers = ~0;

    [Header("Taunts")]
    public bool enableTaunt1 = true;
    public float taunt1Duration = 2f;

    public bool enableTaunt2 = false;
    public float taunt2Duration = 2f;

    public bool enableTaunt3 = false;
    public float taunt3Duration = 2f;

    public bool enableTaunt4 = false;
    public float taunt4Duration = 2f;

    public bool movementCancelsTaunt = true;

    [Header("Combat")]
    public float combatStanceDuration = 5f;
    public float combatStanceDamping = 0.15f;

    [Range(0f, 1f)]
    public float comboWindowStart = 0.4f;

    [Range(0f, 1f)]
    public float comboWindowEnd = 0.65f;

    [Header("Death")]
    public bool enableDeath = true;
    public Behaviour cameraInputController;

    private CharacterController controller;

    private float verticalVelocity;
    private float currentSpeed;

    private bool isWalking;
    private bool isCrouching;
    private bool isDead;

    private float actionTimer;
    private float cooldownTimer;

    private Vector3 dashDirection;

    // Climbing variables
    private Ladder currentLadder;
    private float climbProgress;
    private float climbAnimationInput;
    private float ladderReattachCooldown;

    private float ladderExitTimer;
    private Vector3 ladderExitStartPosition;

    // Swimming variables
    private WaterVolume currentWater;

    // Combat variables
    private float combatTimer;
    private bool comboQueued;
    private float attackEntryTimer;
    private bool attackStateEntered;

    private enum ActionState
    {
        Normal,
        JumpAnticipation,
        Jumping,
        JumpRecovery,
        DashAnticipation,
        Dashing,
        DashRecovery,
        Taunting,
        Punch1,
        Punch2,
        Kicking,
        LadderMounting,
        Climbing,
        LadderDismounting,
        Swimming,
        Dead
    }

    private ActionState actionState = ActionState.Normal;

    private bool IsAttacking =>
        actionState == ActionState.Punch1 ||
        actionState == ActionState.Punch2 ||
        actionState == ActionState.Kicking;

    private bool IsClimbing =>
        actionState == ActionState.LadderMounting ||
        actionState == ActionState.Climbing ||
        actionState == ActionState.LadderDismounting;

    private bool IsSwimming =>
        actionState == ActionState.Swimming;

    // ========================================
    // INITIALIZATION
    // ========================================

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        standingHeight = controller.height;
        standingCenter = controller.center;
        if (cameraInputController == null)
            cameraInputController = FindFirstObjectByType<Unity.Cinemachine.CinemachineInputAxisController>();

        if (cameraTransform == null && Camera.main != null)
            cameraTransform = Camera.main.transform;
    }

    private void Start()
    {
        LockCursor();

        if (animator != null)
            animator.SetBool("IsDead", false);
    }

    private void Update()
    {
        // Disable all input while dead
        if (isDead)
        {
            HandleDeadMovement();
            return;
        }

        Keyboard keyboard = Keyboard.current;
        Mouse mouse = Mouse.current;

        // Death overrides all other actions
        if (enableDeath &&
            keyboard != null &&
            keyboard.xKey.wasPressedThisFrame)
        {
            Die();
            return;
        }

        bool cursorWasLocked =
            Cursor.lockState == CursorLockMode.Locked;

        HandleCursor();
        HandleMovement(keyboard, mouse, cursorWasLocked);
        if (IsAttacking) ApplyAttackHit();
    }

    // ========================================
    // DEATH
    // ========================================

    private void Die()
    {
        if (isDead)
            return;

        isDead = true;
        actionState = ActionState.Dead;

        // Stop movement
        currentSpeed = 0f;
        verticalVelocity = 0f;

        // Cancel action timers
        actionTimer = 0f;
        cooldownTimer = 0f;
        combatTimer = 0f;

        // Cancel movement states
        isCrouching = false;
        isWalking = false;

        // Cancel combat
        comboQueued = false;
        attackStateEntered = false;
        attackEntryTimer = 0f;

        // Cancel climbing
        currentLadder = null;
        climbProgress = 0f;
        climbAnimationInput = 0f;
        ladderExitTimer = 0f;

        // Cancel swimming
        currentWater = null;

        // Restore collisions if dying on a ladder
        controller.enabled = true;

        // Disable camera input
        if (cameraInputController != null)
        {
            cameraInputController.enabled = false;
        }

        if (animator != null)
        {
            // Clear pending animation triggers
            animator.ResetTrigger("Jump");
            animator.ResetTrigger("Dash");
            animator.ResetTrigger("Punch");
            animator.ResetTrigger("Combo");
            animator.ResetTrigger("Kick");
            animator.ResetTrigger("LadderExit");

            // Reset movement parameters
            animator.SetFloat("Speed", 0f);
            animator.SetFloat("CombatStance", 0f);
            animator.SetFloat("ClimbSpeed", 0f);

            // Reset action parameters
            animator.SetBool("IsJumping", false);
            animator.SetBool("IsDashing", false);
            animator.SetBool("IsCrouching", false);
            animator.SetBool("IsClimbing", false);
            animator.SetBool("IsTaunting", false);
            animator.SetBool("IsSwimming", false);

            // Activate death animation
            animator.SetBool("IsDead", true);
        }
    }

    private void HandleDeadMovement()
    {
        if (!controller.enabled)
            return;

        float dt = Time.deltaTime;

        // Keep the dead character on the ground
        if (controller.isGrounded &&
            verticalVelocity < 0f)
        {
            verticalVelocity = -2f;
        }

        // Gravity remains active
        verticalVelocity += gravity * dt;

        controller.Move(
            Vector3.up * verticalVelocity * dt
        );

        if (animator != null)
        {
            animator.SetBool(
                "IsGrounded",
                controller.isGrounded
            );
        }
    }

    // ========================================
    // MOVEMENT AND ACTIONS
    // ========================================

    private void HandleMovement(
        Keyboard keyboard,
        Mouse mouse,
        bool cursorWasLocked)
    {
        if (keyboard == null || cameraTransform == null)
            return;

        float dt = Time.deltaTime;

        cooldownTimer = Mathf.Max(
            0f, cooldownTimer - dt
        );

        ladderReattachCooldown = Mathf.Max(
            0f, ladderReattachCooldown - dt
        );

        // Combat stance countdown
        if (IsAttacking)
            combatTimer = combatStanceDuration;
        else
            combatTimer = Mathf.Max(0f, combatTimer - dt);

        // Handle climbing separately
        if (IsClimbing)
        {
            HandleClimbing(keyboard, dt);
            UpdateAnimator(dt);
            return;
        }

        // ====================================
        // SWIMMING DETECTION
        // ====================================

        if (!IsSwimming)
        {
            WaterVolume water = FindWater();

            if (water != null &&
                water.SurfaceHeight - transform.position.y
                >= swimEntryDepth)
            {
                StartSwimming(water);
            }
        }

        // Handle swimming separately
        if (IsSwimming)
        {
            HandleSwimming(keyboard, dt);
            UpdateAnimator(dt);
            return;
        }

        // Mouse inputs
        bool punchPressed =
            cursorWasLocked &&
            mouse != null &&
            mouse.leftButton.wasPressedThisFrame;

        bool kickPressed =
            cursorWasLocked &&
            mouse != null &&
            mouse.rightButton.wasPressedThisFrame;

        // Walk / run toggle
        if (keyboard.leftCtrlKey.wasPressedThisFrame)
            isWalking = !isWalking;

        // Movement input
        Vector2 input = GetMovementInput(keyboard);

        // Camera-relative movement
        Vector3 moveDirection =
            GetCameraRelativeDirection(input);

        // Ground detection
        bool isGrounded =
            controller.enabled && controller.isGrounded;

        if (isGrounded && verticalVelocity < 0f)
            verticalVelocity = -2f;

        // Animator readiness
        bool animatorReady =
            animator == null ||
            (!animator.IsInTransition(0) &&
             animator.GetCurrentAnimatorStateInfo(0)
                 .IsName("Locomotion"));

        // ====================================
        // LADDER INTERACTION
        // ====================================

        if (keyboard.eKey.wasPressedThisFrame &&
            actionState == ActionState.Normal &&
            !isCrouching &&
            animatorReady &&
            ladderReattachCooldown <= 0f)
        {
            Ladder nearbyLadder = FindNearbyLadder();

            if (nearbyLadder != null)
            {
                StartClimbing(nearbyLadder);
                UpdateAnimator(dt);
                return;
            }
        }

        // ====================================
        // CROUCH TOGGLE
        // ====================================

        bool crouchToggled = false;

        if (keyboard.cKey.wasPressedThisFrame &&
            actionState == ActionState.Normal &&
            isGrounded)
        {
            if (!isCrouching || CanStand())
            {
                SetCrouch(!isCrouching);
                crouchToggled = true;
            }
        }

        // Start new actions
        if (actionState == ActionState.Normal &&
            isGrounded &&
            animatorReady &&
            !isCrouching &&
            !crouchToggled)
        {
            // DASH
            if (keyboard.leftShiftKey.wasPressedThisFrame &&
                cooldownTimer <= 0f)
            {
                actionState = ActionState.DashAnticipation;
                actionTimer = dashAnticipation;

                dashDirection = transform.forward;

                if (animator != null)
                    animator.SetTrigger("Dash");
            }

            // JUMP
            else if (keyboard.spaceKey.wasPressedThisFrame)
            {
                actionState = ActionState.JumpAnticipation;
                actionTimer = jumpAnticipation;

                if (animator != null)
                    animator.SetTrigger("Jump");
            }

            // PUNCH
            else if (punchPressed && animator != null)
            {
                StartAttack(ActionState.Punch1, "Punch");
                punchPressed = false;
            }

            // KICK
            else if (kickPressed && animator != null)
            {
                StartAttack(ActionState.Kicking, "Kick");
            }

            // TAUNT 1
            else if (keyboard.digit1Key.wasPressedThisFrame &&
                     enableTaunt1)
            {
                StartTaunt(1, taunt1Duration);
            }

            // TAUNT 2
            else if (keyboard.digit2Key.wasPressedThisFrame &&
                     enableTaunt2)
            {
                StartTaunt(2, taunt2Duration);
            }

            // TAUNT 3
            else if (keyboard.digit3Key.wasPressedThisFrame &&
                     enableTaunt3)
            {
                StartTaunt(3, taunt3Duration);
            }

            // TAUNT 4
            else if (keyboard.digit4Key.wasPressedThisFrame &&
                     enableTaunt4)
            {
                StartTaunt(4, taunt4Duration);
            }
        }

        Vector3 movement = Vector3.zero;

        switch (actionState)
        {
            // NORMAL MOVEMENT
            case ActionState.Normal:

                movement = GetNormalMovement(
                    input, moveDirection, dt
                );

                break;

            // JUMP ANTICIPATION
            case ActionState.JumpAnticipation:

                currentSpeed = 0f;
                actionTimer -= dt;

                if (actionTimer <= 0f)
                {
                    verticalVelocity = Mathf.Sqrt(
                        jumpHeight * -2f * gravity
                    );

                    actionState = ActionState.Jumping;
                }

                break;

            // JUMPING
            case ActionState.Jumping:

                movement = GetNormalMovement(
                    input, moveDirection, dt
                );

                break;

            // JUMP RECOVERY
            case ActionState.JumpRecovery:

                currentSpeed = 0f;
                actionTimer -= dt;

                if (actionTimer <= 0f)
                    actionState = ActionState.Normal;

                break;

            // DASH ANTICIPATION
            case ActionState.DashAnticipation:

                currentSpeed = 0f;
                actionTimer -= dt;

                if (actionTimer <= 0f)
                {
                    actionState = ActionState.Dashing;
                    actionTimer = dashDuration;

                    movement = dashDirection * dashSpeed;
                    actionTimer -= dt;
                }

                break;

            // DASHING
            case ActionState.Dashing:

                movement = dashDirection * dashSpeed;
                actionTimer -= dt;

                if (actionTimer <= 0f)
                {
                    actionState = ActionState.DashRecovery;
                    actionTimer = dashRecovery;
                }

                break;

            // DASH RECOVERY
            case ActionState.DashRecovery:

                currentSpeed = 0f;
                actionTimer -= dt;

                if (actionTimer <= 0f)
                {
                    actionState = ActionState.Normal;
                    cooldownTimer = dashCooldown;
                }

                break;

            // TAUNTING
            case ActionState.Taunting:

                currentSpeed = 0f;
                actionTimer -= dt;

                if (actionTimer <= 0f ||
                    (movementCancelsTaunt &&
                     input.sqrMagnitude > 0.01f))
                {
                    actionState = ActionState.Normal;
                }

                break;

            // FIRST PUNCH
            case ActionState.Punch1:

                currentSpeed = 0f;
                HandlePunchCombo(punchPressed, dt);

                break;

            // SECOND PUNCH
            case ActionState.Punch2:

                currentSpeed = 0f;
                CheckAttackFinished("Punch2", dt);

                break;

            // KICK
            case ActionState.Kicking:

                currentSpeed = 0f;
                CheckAttackFinished("Kick", dt);

                break;
        }

        // Apply gravity
        verticalVelocity += gravity * dt;
        movement.y = verticalVelocity;

        CollisionFlags flags =
            controller.Move(movement * dt);

        // Stop upward velocity when hitting a ceiling
        if ((flags & CollisionFlags.Above) != 0 &&
            verticalVelocity > 0f)
        {
            verticalVelocity = 0f;
        }

        // Jump landing
        if (actionState == ActionState.Jumping &&
            controller.isGrounded &&
            verticalVelocity <= 0f)
        {
            actionState = ActionState.JumpRecovery;
            actionTimer = jumpRecovery;
            verticalVelocity = -2f;
        }

        UpdateAnimator(dt);
    }

    // ========================================
    // SHARED MOVEMENT INPUT
    // ========================================

    public bool CanStand()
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

    private Vector2 GetMovementInput(Keyboard keyboard)
    {
        Vector2 input = Vector2.zero;

        if (keyboard.wKey.isPressed) input.y += 1;
        if (keyboard.sKey.isPressed) input.y -= 1;
        if (keyboard.dKey.isPressed) input.x += 1;
        if (keyboard.aKey.isPressed) input.x -= 1;

        return Vector2.ClampMagnitude(input, 1f);
    }

    private Vector3 GetCameraRelativeDirection(
        Vector2 input)
    {
        Vector3 cameraForward = cameraTransform.forward;
        Vector3 cameraRight = cameraTransform.right;

        cameraForward.y = 0f;
        cameraRight.y = 0f;

        cameraForward.Normalize();
        cameraRight.Normalize();

        Vector3 direction =
            cameraForward * input.y +
            cameraRight * input.x;

        return direction.normalized;
    }

    private void RotateTowards(
        Vector3 direction,
        float speed,
        float dt)
    {
        if (direction.sqrMagnitude <= 0.001f)
            return;

        Quaternion targetRotation =
            Quaternion.LookRotation(direction);

        transform.rotation = Quaternion.Slerp(
            transform.rotation,
            targetRotation,
            1f - Mathf.Exp(-speed * dt)
        );
    }

    // ========================================
    // NORMAL LOCOMOTION
    // ========================================

    private Vector3 GetNormalMovement(
        Vector2 input,
        Vector3 moveDirection,
        float dt)
    {
        float targetSpeed;

        if (isCrouching)
            targetSpeed = crouchSpeed;
        else if (isWalking)
            targetSpeed = walkSpeed;
        else
            targetSpeed = runSpeed;

        if (input.sqrMagnitude < 0.01f)
            targetSpeed = 0f;

        currentSpeed = Mathf.MoveTowards(
            currentSpeed,
            targetSpeed,
            acceleration * dt
        );

        RotateTowards(
            moveDirection,
            rotationSpeed,
            dt
        );

        return transform.forward * currentSpeed;
    }

    // ========================================
    // SWIMMING: WATER DETECTION
    // ========================================

    private WaterVolume FindWater()
    {
        Collider[] colliders = Physics.OverlapSphere(
            transform.position + Vector3.up * 0.1f,
            0.15f,
            waterLayers,
            QueryTriggerInteraction.Collide
        );

        WaterVolume bestWater = null;

        foreach (Collider col in colliders)
        {
            WaterVolume water =
                col.GetComponentInParent<WaterVolume>();

            if (water == null)
                continue;

            if (bestWater == null ||
                water.SurfaceHeight > bestWater.SurfaceHeight)
            {
                bestWater = water;
            }
        }

        return bestWater;
    }

    // ========================================
    // SWIMMING: ENTER WATER
    // ========================================

    private void StartSwimming(WaterVolume water)
    {
        currentWater = water;

        actionState = ActionState.Swimming;

        currentSpeed = 0f;
        verticalVelocity = 0f;
        actionTimer = 0f;

        isCrouching = false;

        comboQueued = false;
        attackStateEntered = false;

        controller.enabled = true;

        // Cancel pending animation triggers
        if (animator != null)
        {
            animator.ResetTrigger("Jump");
            animator.ResetTrigger("Dash");
            animator.ResetTrigger("Punch");
            animator.ResetTrigger("Combo");
            animator.ResetTrigger("Kick");
            animator.ResetTrigger("LadderExit");
        }
    }

    // ========================================
    // SWIMMING: MOVEMENT
    // ========================================

    private void HandleSwimming(
        Keyboard keyboard,
        float dt)
    {
        WaterVolume water = FindWater();

        // Left the water volume
        if (water == null)
        {
            StopSwimming();
            return;
        }

        currentWater = water;

        // Movement input
        Vector2 input = GetMovementInput(keyboard);

        Vector3 swimDirection =
            GetCameraRelativeDirection(input);

        float targetSpeed =
            input.sqrMagnitude > 0.01f
            ? swimSpeed
            : 0f;

        // Smooth swimming acceleration
        currentSpeed = Mathf.MoveTowards(
            currentSpeed,
            targetSpeed,
            swimAcceleration * dt
        );

        // Rotate towards swimming direction
        RotateTowards(
            swimDirection,
            swimRotationSpeed,
            dt
        );

        // Maintain floating height
        float targetY =
            currentWater.SurfaceHeight - swimFloatDepth;

        float nextY = Mathf.MoveTowards(
            transform.position.y,
            targetY,
            buoyancySpeed * dt
        );

        // Horizontal swimming movement
        Vector3 movement =
            transform.forward * currentSpeed * dt;

        // Vertical buoyancy movement
        movement.y =
            nextY - transform.position.y;

        // Disable gravity while swimming
        verticalVelocity = 0f;

        // Preserve physical collisions
        controller.Move(movement);

        // Return to walking in shallow water
        if (HasShallowGround())
        {
            StopSwimming();
        }
    }

    // ========================================
    // SWIMMING: SHALLOW WATER DETECTION
    // ========================================

    private bool HasShallowGround()
    {
        if (currentWater == null)
            return false;

        Vector3 origin =
            transform.position + Vector3.up * 0.3f;

        RaycastHit[] hits = Physics.RaycastAll(
            origin,
            Vector3.down,
            0.6f,
            swimGroundLayers,
            QueryTriggerInteraction.Ignore
        );

        foreach (RaycastHit hit in hits)
        {
            // Ignore the player's own colliders
            if (hit.transform.IsChildOf(transform))
                continue;

            // Ignore walls and steep surfaces
            if (Vector3.Angle(hit.normal, Vector3.up)
                > controller.slopeLimit)
            {
                continue;
            }

            float groundDepth =
                currentWater.SurfaceHeight - hit.point.y;

            if (groundDepth <= swimExitDepth)
                return true;
        }

        return false;
    }

    // ========================================
    // SWIMMING: EXIT WATER
    // ========================================

    private void StopSwimming()
    {
        currentWater = null;

        verticalVelocity = -2f;
        currentSpeed = 0f;

        actionState = ActionState.Normal;
    }

    // ========================================
    // LADDER DETECTION
    // ========================================

    private Ladder FindNearbyLadder()
    {
        Vector3 detectionOrigin =
            transform.position + Vector3.up;

        Collider[] nearbyColliders = Physics.OverlapSphere(
            detectionOrigin,
            ladderDetectionDistance,
            ladderLayers,
            QueryTriggerInteraction.Collide
        );

        Ladder closestLadder = null;
        float closestDistance = float.MaxValue;

        foreach (Collider col in nearbyColliders)
        {
            Ladder ladder =
                col.GetComponentInParent<Ladder>();

            if (ladder == null || !ladder.IsValid)
                continue;

            if (col != ladder.interactionZone)
                continue;

            float progress = ladder.GetClosestProgress(
                transform.position
            );

            Vector3 climbPosition =
                ladder.GetClimbPosition(progress);

            float distance = Vector3.Distance(
                transform.position,
                climbPosition
            );

            if (distance < closestDistance &&
                distance <= ladderDetectionDistance)
            {
                closestDistance = distance;
                closestLadder = ladder;
            }
        }

        return closestLadder;
    }

    // ========================================
    // START CLIMBING
    // ========================================

    private void StartClimbing(Ladder ladder)
    {
        currentLadder = ladder;

        climbProgress = ladder.GetClosestProgress(
            transform.position
        );

        currentSpeed = 0f;
        verticalVelocity = 0f;
        climbAnimationInput = 0f;
        isCrouching = false;

        actionState = ActionState.LadderMounting;

        // Disable physical collisions during climbing
        controller.enabled = false;
    }

    // ========================================
    // CLIMBING MOVEMENT
    // ========================================

    private void HandleClimbing(
        Keyboard keyboard,
        float dt)
    {
        if (currentLadder == null || !currentLadder.IsValid)
        {
            StopClimbing();
            return;
        }

        currentSpeed = 0f;
        verticalVelocity = 0f;

        // Lock input during ladder exit
        if (actionState == ActionState.LadderDismounting)
        {
            HandleLadderExit(dt);
            return;
        }

        // E releases the ladder
        if (keyboard.eKey.wasPressedThisFrame)
        {
            StopClimbing();
            return;
        }

        // Face ladder
        Vector3 facing = currentLadder.transform.forward;
        facing.y = 0f;

        RotateTowards(
            facing.normalized,
            ladderRotationSpeed,
            dt
        );

        switch (actionState)
        {
            // MOUNTING
            case ActionState.LadderMounting:

                climbAnimationInput = 0f;

                Vector3 mountPosition =
                    currentLadder.GetClimbPosition(
                        climbProgress
                    );

                MoveTowardsPosition(
                    mountPosition,
                    ladderMountSpeed,
                    dt
                );

                if (Vector3.Distance(
                        transform.position,
                        mountPosition) < 0.05f)
                {
                    transform.position = mountPosition;
                    actionState = ActionState.Climbing;
                }

                break;

            // CLIMBING UP AND DOWN
            case ActionState.Climbing:

                float verticalInput = 0f;

                if (keyboard.wKey.isPressed)
                    verticalInput += 1f;

                if (keyboard.sKey.isPressed)
                    verticalInput -= 1f;

                float ladderLength = Mathf.Max(
                    0.01f,
                    currentLadder.GetLength()
                );

                float previousProgress = climbProgress;

                climbProgress = Mathf.Clamp01(
                    climbProgress +
                    verticalInput *
                    climbSpeed *
                    dt / ladderLength
                );

                // Direct positioning without collisions
                transform.position =
                    currentLadder.GetClimbPosition(
                        climbProgress
                    );

                // Animate only while moving
                climbAnimationInput =
                    Mathf.Abs(
                        climbProgress - previousProgress
                    ) > 0.000001f
                    ? verticalInput * climbAnimationSpeed
                    : 0f;

                // Automatically exit at the top
                if (climbProgress >= 0.98f &&
                    verticalInput > 0f)
                {
                    StartLadderExit();
                }

                // Release ladder at the bottom
                else if (climbProgress <= 0.005f &&
                         verticalInput < 0f)
                {
                    StopClimbing();
                }

                break;
        }
    }

    // ========================================
    // LADDER EXIT
    // ========================================

    private void StartLadderExit()
    {
        actionState = ActionState.LadderDismounting;

        ladderExitTimer = 0f;
        ladderExitStartPosition = transform.position;

        climbAnimationInput = 0f;
        currentSpeed = 0f;
        verticalVelocity = 0f;

        // Face ladder exactly
        Vector3 facing = currentLadder.transform.forward;
        facing.y = 0f;

        if (facing.sqrMagnitude > 0.001f)
        {
            transform.rotation =
                Quaternion.LookRotation(facing.normalized);
        }

        if (animator != null)
        {
            animator.ResetTrigger("LadderExit");
            animator.SetTrigger("LadderExit");
        }
    }

    private void HandleLadderExit(float dt)
    {
        ladderExitTimer += dt;

        climbAnimationInput = 0f;
        currentSpeed = 0f;
        verticalVelocity = 0f;

        float delay = Mathf.Max(
            0f, ladderExitDelay
        );

        float liftDuration = Mathf.Max(
            0.01f, ladderExitLiftDuration
        );

        float forwardDuration = Mathf.Max(
            0.01f, ladderExitForwardDuration
        );

        float settleDuration = Mathf.Max(
            0.01f, ladderExitSettleDuration
        );

        float movementTime =
            ladderExitTimer - delay;

        Vector3 liftPosition =
            currentLadder.exitLiftPoint.position;

        Vector3 exitPosition =
            currentLadder.exitPoint.position;

        Vector3 aboveExit = new Vector3(
            exitPosition.x,
            liftPosition.y,
            exitPosition.z
        );

        Vector3 targetPosition;

        // PHASE 1: ANTICIPATION
        if (movementTime < 0f)
        {
            targetPosition = ladderExitStartPosition;
        }

        // PHASE 2: LIFT UPWARDS
        else if (movementTime < liftDuration)
        {
            float t = Mathf.Clamp01(
                movementTime / liftDuration
            );

            t = Mathf.SmoothStep(0f, 1f, t);

            targetPosition = Vector3.Lerp(
                ladderExitStartPosition,
                liftPosition,
                t
            );
        }

        // PHASE 3: MOVE FORWARD
        else if (movementTime <
                 liftDuration + forwardDuration)
        {
            float t = Mathf.Clamp01(
                (movementTime - liftDuration) /
                forwardDuration
            );

            t = Mathf.SmoothStep(0f, 1f, t);

            targetPosition = Vector3.Lerp(
                liftPosition,
                aboveExit,
                t
            );
        }

        // PHASE 4: SETTLE ON PLATFORM
        else
        {
            float t = Mathf.Clamp01(
                (movementTime -
                 liftDuration -
                 forwardDuration) /
                settleDuration
            );

            t = Mathf.SmoothStep(0f, 1f, t);

            targetPosition = Vector3.Lerp(
                aboveExit,
                exitPosition,
                t
            );
        }

        // Ignore collision geometry throughout exit
        transform.position = targetPosition;

        float totalMovementDuration =
            delay +
            liftDuration +
            forwardDuration +
            settleDuration;

        float totalExitDuration = Mathf.Max(
            ladderExitDuration,
            totalMovementDuration
        );

        // Finish exit
        if (ladderExitTimer >= totalExitDuration)
        {
            transform.position = exitPosition;

            StopClimbing();
        }
    }

    // ========================================
    // SCRIPTED POSITIONING
    // ========================================

    private void MoveTowardsPosition(
        Vector3 target,
        float speed,
        float dt)
    {
        transform.position = Vector3.MoveTowards(
            transform.position,
            target,
            speed * dt
        );
    }

    // ========================================
    // STOP CLIMBING
    // ========================================

    private void StopClimbing()
    {
        currentLadder = null;

        climbProgress = 0f;
        climbAnimationInput = 0f;
        ladderExitTimer = 0f;

        currentSpeed = 0f;
        verticalVelocity = -2f;

        ladderReattachCooldown = 0.25f;

        actionState = ActionState.Normal;

        // Restore physical collisions
        controller.enabled = true;

        if (animator != null)
            animator.ResetTrigger("LadderExit");
    }

    // ========================================
    // COMBAT SYSTEM
    // ========================================

    private void StartAttack(
        ActionState newState,
        string trigger)
    {
        actionState = newState;
        attackHitApplied = false;

        currentSpeed = 0f;
        combatTimer = combatStanceDuration;

        comboQueued = false;
        attackStateEntered = false;
        attackEntryTimer = 0f;

        animator.ResetTrigger("Punch");
        animator.ResetTrigger("Combo");
        animator.ResetTrigger("Kick");

        animator.SetTrigger(trigger);
    }

    private void HandlePunchCombo(
        bool punchPressed,
        float dt)
    {
        if (animator == null)
        {
            FinishAttack();
            return;
        }

        AnimatorStateInfo state =
            animator.GetCurrentAnimatorStateInfo(0);

        bool inPunch1 = state.IsName("Punch1");

        // Buffer the second punch input
        if (punchPressed &&
            (!inPunch1 ||
             state.normalizedTime <= comboWindowEnd))
        {
            comboQueued = true;
        }

        // Execute second punch during combo window
        if (inPunch1 &&
            !animator.IsInTransition(0) &&
            comboQueued &&
            state.normalizedTime >= comboWindowStart &&
            state.normalizedTime <= comboWindowEnd)
        {
            StartAttack(ActionState.Punch2, "Combo");
            return;
        }

        // Clear expired combo input
        if (inPunch1 &&
            state.normalizedTime > comboWindowEnd)
        {
            comboQueued = false;
        }

        CheckAttackFinished("Punch1", dt);
    }

    private void CheckAttackFinished(
        string stateName,
        float dt)
    {
        if (animator == null)
        {
            FinishAttack();
            return;
        }

        AnimatorStateInfo currentState =
            animator.GetCurrentAnimatorStateInfo(0);

        if (currentState.IsName(stateName))
        {
            attackStateEntered = true;
        }

        // Return control after reaching locomotion
        if (attackStateEntered &&
            !animator.IsInTransition(0) &&
            currentState.IsName("Locomotion"))
        {
            FinishAttack();
            return;
        }

        // Fallback if attack state cannot be entered
        if (!attackStateEntered)
        {
            attackEntryTimer += dt;

            if (attackEntryTimer > 1.5f)
            {
                Debug.LogWarning(
                    "Could not enter attack state: " +
                    stateName
                );

                FinishAttack();
            }
        }
    }

    private void FinishAttack()
    {
        actionState = ActionState.Normal;

        comboQueued = false;
        attackStateEntered = false;
        combatTimer = combatStanceDuration;

        if (animator != null)
        {
            animator.ResetTrigger("Punch");
            animator.ResetTrigger("Combo");
            animator.ResetTrigger("Kick");
        }
    }

    // ========================================
    // TAUNTS
    // ========================================

    private void StartTaunt(
        int tauntNumber,
        float duration)
    {
        actionState = ActionState.Taunting;
        actionTimer = duration;
        currentSpeed = 0f;

        if (animator != null)
        {
            animator.SetInteger(
                "TauntIndex", tauntNumber
            );

            animator.SetBool("IsTaunting", true);
        }
    }

    // ========================================
    // ANIMATOR
    // ========================================

    private void UpdateAnimator(float dt)
    {
        if (animator == null)
            return;

        animator.SetFloat(
            "Speed",
            currentSpeed,
            animationDamping,
            dt
        );

        animator.SetBool(
            "IsGrounded",
            controller.enabled &&
            controller.isGrounded &&
            !IsSwimming
        );

        animator.SetBool(
            "IsCrouching",
            isCrouching
        );

        animator.SetBool(
            "IsJumping",
            actionState == ActionState.JumpAnticipation ||
            actionState == ActionState.Jumping ||
            actionState == ActionState.JumpRecovery
        );

        animator.SetBool(
            "IsDashing",
            actionState == ActionState.DashAnticipation ||
            actionState == ActionState.Dashing ||
            actionState == ActionState.DashRecovery
        );

        animator.SetBool(
            "IsTaunting",
            actionState == ActionState.Taunting
        );

        animator.SetFloat(
            "CombatStance",
            combatTimer > 0f ? 1f : 0f,
            combatStanceDamping,
            dt
        );

        animator.SetBool(
            "IsClimbing",
            IsClimbing
        );

        animator.SetFloat(
            "ClimbSpeed",
            climbAnimationInput
        );

        animator.SetBool(
            "IsSwimming",
            IsSwimming
        );

        animator.SetBool(
            "IsDead",
            isDead
        );
    }

    // ========================================
    // CURSOR
    // ========================================

    private void HandleCursor()
    {
        if (Keyboard.current != null &&
            Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        if (Mouse.current != null &&
            Mouse.current.leftButton.wasPressedThisFrame &&
            Cursor.lockState != CursorLockMode.Locked)
        {
            LockCursor();
        }
    }

    private void LockCursor()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    // ========================================
    // CLEANUP
    // ========================================

    private void OnDisable()
    {
        if (controller != null && IsClimbing)
        {
            StopClimbing();

            if (animator != null)
            {
                animator.SetBool("IsClimbing", false);
                animator.SetFloat("ClimbSpeed", 0f);
            }
        }

        if (IsSwimming)
        {
            StopSwimming();

            if (animator != null)
                animator.SetBool("IsSwimming", false);
        }
    }
}
