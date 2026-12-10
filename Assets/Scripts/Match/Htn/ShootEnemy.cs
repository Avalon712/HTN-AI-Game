using UniHTN;

public sealed class ShootEnemy : PrimitiveTask
{
    protected override ETaskExecuteStatus OnExecute(PlanAgent agent)
    {
        BotMotor motor = agent.go.GetComponent<BotMotor>();
        return motor != null ? motor.TickShoot() : ETaskExecuteStatus.Failed;
    }
}
