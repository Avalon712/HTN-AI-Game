using UniHTN;

public sealed class ThrowSmoke : PrimitiveTask
{
    protected override ETaskExecuteStatus OnExecute(PlanAgent agent)
    {
        BotMotor motor = agent.go.GetComponent<BotMotor>();
        return motor != null ? motor.TickSmoke() : ETaskExecuteStatus.Failed;
    }
}
