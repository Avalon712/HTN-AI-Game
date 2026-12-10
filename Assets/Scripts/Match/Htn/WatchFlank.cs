using UniHTN;

public sealed class WatchFlank : PrimitiveTask
{
    protected override ETaskExecuteStatus OnExecute(PlanAgent agent)
    {
        BotMotor motor = agent.go.GetComponent<BotMotor>();
        return motor != null ? motor.TickHold(true) : ETaskExecuteStatus.Failed;
    }
}
