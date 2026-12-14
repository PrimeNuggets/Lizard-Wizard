using System.Linq;
using UnityEngine;

public class AttackState : EnemyState
{
    private readonly Movement.Physics physics = new Movement.Physics();
    private bool endsOnLanding;
    private bool airborne;
    private Vector3 lungeDirection;
    private float lungeTimeRemaining;
    private float lungeDistanceRemaining;
    private Entity data => enemy.entityData;
    private AttackData attack => enemy.currentAttack;
    public AttackState(EnemyAI enemy) : base(enemy)
    {
    }

    public override EnemyAI.AIStates Type => EnemyAI.AIStates.Attack;

    public override void Enter()
    {
        airborne = false;
        endsOnLanding = false;
        data.attackBounced = false;
        if (enemy.Target != null)
        {
            Vector3 direction = enemy.Target.transform.position - enemy.transform.position;
            direction.y = 0f;
            if (direction.sqrMagnitude > 0.0001f)
            {
                Vector3 offsetDirection = Quaternion.AngleAxis(attack.facingOffset, Vector3.up) * direction.normalized;
                data.SetAttackFacing(offsetDirection);
            }
        }
        lungeTimeRemaining = 0f;
        switch (attack.GetMovementType())
        {
            case 'l':
                BeginLunge();
                break;
            case 'j':
                endsOnLanding = attack.flags.Contains("no_animtime");
                var gravity = physics.applyGravity(0f, 1f);
                data.jumpHeight.Set(data.jumpHeight.GetMax() * attack.jumpMod);

                data.PlayJump(gravity);

                if (enemy.Target != null)
                {
                    AimJump(enemy.Target.transform.position, gravity);
                }
                break;
        }

        data.animator.SetBool(enemy.currentAttackEntry.animatorBool, true);

        //Change state times & cooldowns depending on the attack
        if (!enemy.actionStateTimes.TryGetValue(EnemyAI.AIStates.Attack, out var timer))
        {
            timer = new EnemyAI.StateTimer();
            enemy.actionStateTimes[EnemyAI.AIStates.Attack] = timer;
        }
        timer.maxTime = attack.anim.length;
        enemy.stateTimer = timer;

        enemy.prevAttack = attack.attackId;
    }
    public override Vector2 Tick()
    {
        switch (attack.GetMovementType())
        {
            case 'j':
                SteerJump();
                break;
            case 'l':
                TickLunge();
                break;
        }
        bool finished;
        if (endsOnLanding)
        {
            bool grounded = data.entChar.isGrounded;
            if (!grounded) airborne = true;

            finished = airborne && grounded;
        } else
        {
            finished = enemy.StateTimeTicked();
        }

        if (finished)
        {
            data.animator.SetBool(enemy.currentAttackEntry.animatorBool, false);

            if (!enemy.IsOnCooldown(EnemyAI.AIStates.Chase))
            {
                enemy.ChangeState(EnemyAI.AIStates.Chase);
            } else if (!enemy.IsOnCooldown(EnemyAI.AIStates.Idle))
            {
                enemy.ChangeState(EnemyAI.AIStates.Idle);
            }
        }
        return base.Tick(); //preserve the previous state's movement
    }
    public override void Exit()
    {
        switch (attack.GetMovementType())
        {
            case 'l':
                data.momentum.x = -data.storedMomentum.x;
                data.momentum.z = -data.storedMomentum.z;
                break;
        }
        lungeTimeRemaining = 0f;
        enemy.StartAttackCooldown(attack);
        
        data.attackFacingLocked = false;
        data.animator.SetBool(enemy.currentAttackEntry.animatorBool, false);
    }
    private void AimJump(Vector3 targetPosition, float gravity)
    {
        CharacterController attackerController = data.entChar;

        CharacterController targetController = enemy.Target.GetComponentInParent<CharacterController>();

        Vector3 landingPoint = targetController != null ? targetController.bounds.center : targetPosition;

        float landingHeight = targetController != null ? targetController.bounds.max.y : targetPosition.y;

        float startingHeight = attackerController.bounds.min.y;
        float heightDifference = landingHeight - startingHeight;

        float gravityStrength = Mathf.Abs(gravity);
        if (gravityStrength < 0.0001f) return;

        // Ensure the arc clears the target's top by at least 0.25 units.
        float minimumRise = Mathf.Max(0f, heightDifference) + 0.25f;

        float verticalSpeed = Mathf.Max(data.momentum.y, Mathf.Sqrt(2f * gravityStrength * minimumRise));

        data.momentum.y = verticalSpeed;

        // Descending time at which the spider's feet reach target height.
        float discriminant = (verticalSpeed * verticalSpeed) - (2f * gravityStrength * heightDifference);

        float flightTime = (verticalSpeed + Mathf.Sqrt(Mathf.Max(0f, discriminant))) / gravityStrength;

        if (targetController != null)
        {
            Vector3 targetVelocity = targetController.velocity;
            targetVelocity.y = 0;

            landingPoint += targetVelocity * flightTime;
        }

        Vector3 horizontalDistance = landingPoint - attackerController.bounds.center;

        horizontalDistance.y = 0f;

        Vector3 horizontalVelocity = horizontalDistance / Mathf.Max(flightTime, 0.001f);
        float maxSpeed = data.speed.GetCurrent() * attack.speedMod;
        horizontalVelocity = Vector3.ClampMagnitude(horizontalVelocity, maxSpeed);

        data.momentum.x = horizontalVelocity.x - data.storedMomentum.x;
        data.momentum.z = horizontalVelocity.z - data.storedMomentum.z;
    }
    private void SteerJump()
    {
        if (enemy.Target == null) return;
        if (data.attackBounced) return;

        float verticalSpeed = data.momentum.y;
        if (verticalSpeed <= 0f) return;

        float gravity = Mathf.Abs(physics.applyGravity(0f, 1f));
        if (gravity < 0.0001f) return;

        var targetController = enemy.Target.GetComponentInParent<CharacterController>();
        if (targetController == null) return;

        Vector3 targetPos = targetController.bounds.center;
        float targetHeight = targetController.bounds.max.y;

        float heightDiff = targetHeight - data.entChar.bounds.min.y;
        float discriminant = verticalSpeed * verticalSpeed - 2 * gravity * heightDiff;
        if (discriminant < 0f) return;

        float remainingTime = (verticalSpeed + Mathf.Sqrt(discriminant)) / gravity;
        if (remainingTime < 0.05f) return;

        Vector3 targetVel = targetController.velocity;
        targetVel.y = 0f;
        targetPos += targetVel * remainingTime;
        Vector3 offset = targetPos - data.entChar.bounds.center;
        offset.y = 0f;

        float maxSpeed = data.speed.GetCurrent() * attack.speedMod;
        Vector3 desiredVel = Vector3.ClampMagnitude(offset / remainingTime, maxSpeed);
        Vector3 currentVel = data.momentum + data.storedMomentum;
        currentVel.y = 0f;

        const float steeringAccel = 12f;
        Vector3 steeredVel = Vector3.MoveTowards(currentVel, desiredVel, steeringAccel * Time.fixedDeltaTime);
        data.momentum.x = steeredVel.x - data.storedMomentum.x;
        data.momentum.z = steeredVel.z - data.storedMomentum.z;
    }
    private void BeginLunge()
    {
        if (enemy.Target == null) return;
        Vector3 offset = enemy.Target.transform.position - enemy.transform.position;
        offset.y = 0;
        lungeDirection = offset.normalized;
        
        var targetCtrl = enemy.Target.GetComponentInParent<CharacterController>();

        float stopDist = data.entChar.radius + targetCtrl.radius + 0.15f;

        lungeDistanceRemaining = Mathf.Max(0, offset.magnitude - stopDist);

        lungeTimeRemaining = attack.lungeDuration;
    }
    private void TickLunge()
    {
        if (data.attackBounced)
        {
            lungeTimeRemaining = 0f;
            return;
        }
        
        Vector3 horizontalVel = Vector3.zero;

        if (lungeTimeRemaining > 0f)
        {
            float dt = Time.fixedDeltaTime;
            float speed = data.speed.GetCurrent() * attack.speedMod;

            float travel = Mathf.Min(speed * Mathf.Min(dt, lungeTimeRemaining, Mathf.Max(lungeDistanceRemaining, 0f)));

            horizontalVel = lungeDirection * (travel / dt);

            lungeDistanceRemaining = Mathf.Max(0f, lungeDistanceRemaining - travel);
            lungeTimeRemaining = Mathf.Max(0f, lungeTimeRemaining - dt);
        }

        data.momentum.x = horizontalVel.x - data.storedMomentum.x;
        data.momentum.z = horizontalVel.z - data.storedMomentum.z;
    }
}
