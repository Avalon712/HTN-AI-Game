using UniHTN;

public sealed class PlantBomb : PrimitiveTask
{
    protected override ETaskExecuteStatus OnExecute(PlanAgent agent)
    {
        BotMotor motor = agent.go.GetComponent<BotMotor>();
        return motor != null ? motor.TickPlant() : ETaskExecuteStatus.Failed;
    }
}
