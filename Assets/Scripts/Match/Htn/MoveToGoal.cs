using UniHTN;

public sealed class MoveToGoal : PrimitiveTask
{
    protected override ETaskExecuteStatus OnExecute(PlanAgent agent)
    {
        BotMotor motor = agent.go.GetComponent<BotMotor>();
        return motor != null ? motor.TickMove() : ETaskExecuteStatus.Failed;
    }
}
