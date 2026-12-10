using UniHTN;

public sealed class Retreat : PrimitiveTask
{
    protected override ETaskExecuteStatus OnExecute(PlanAgent agent)
    {
        BotMotor motor = agent.go.GetComponent<BotMotor>();
        return motor != null ? motor.TickRetreat() : ETaskExecuteStatus.Failed;
    }
}
