using UniHTN;

public sealed class ChooseGoal : PrimitiveTask
{
    protected override ETaskExecuteStatus OnExecute(PlanAgent agent)
    {
        BotMotor motor = agent.go.GetComponent<BotMotor>();
        return motor != null ? motor.TickChoose() : ETaskExecuteStatus.Failed;
    }
}
