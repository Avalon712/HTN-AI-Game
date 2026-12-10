using UniHTN;

public sealed class DefuseBomb : PrimitiveTask
{
    protected override ETaskExecuteStatus OnExecute(PlanAgent agent)
    {
        BotMotor motor = agent.go.GetComponent<BotMotor>();
        return motor != null ? motor.TickDefuse() : ETaskExecuteStatus.Failed;
    }
}
