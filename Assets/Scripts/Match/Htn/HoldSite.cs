using UniHTN;

public sealed class HoldSite : PrimitiveTask
{
    protected override ETaskExecuteStatus OnExecute(PlanAgent agent)
    {
        BotMotor motor = agent.go.GetComponent<BotMotor>();
        return motor != null ? motor.TickHold(false) : ETaskExecuteStatus.Failed;
    }
}
