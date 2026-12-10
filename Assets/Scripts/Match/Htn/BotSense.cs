using Game;
using UniHTN;

public sealed class BotSense : Sensor
{
    protected override void OnUpdateWorldState(in SensorAgent agent)
    {
        BotMotor motor = agent.go.GetComponent<BotMotor>();
        bool alive = motor != null && motor.Alive && MatchWorld.Live;
        if (motor != null && alive)
        {
            motor.Refresh();
        }

        agent.TrySet(WorldKeys.Bot.Alive, alive);
        agent.TrySet(WorldKeys.Bot.HasTarget, alive && motor.HasTarget);
        agent.TrySet(WorldKeys.Bot.LowHp, alive && motor.LowHp);
        agent.TrySet(WorldKeys.Bot.Role, motor != null ? (byte)motor.Role : (byte)0);
        agent.TrySet(WorldKeys.Bot.AtGoal, alive && motor.AtGoal);
        agent.TrySet(WorldKeys.Bot.RouteDone, alive && motor.RouteDone);
        agent.TrySet(WorldKeys.Bot.BombCarrier, alive && motor.BombCarrier);
        agent.TrySet(WorldKeys.Bot.CanPlant, alive && motor.CanPlant);
        agent.TrySet(WorldKeys.Bot.CanDefuse, alive && motor.CanDefuse);
        agent.TrySet(WorldKeys.Bot.ShouldSmoke, alive && motor.ShouldSmoke);
        agent.TrySet(WorldKeys.Bot.HasSmoke, alive && motor.HasSmoke);
        agent.TrySet(WorldKeys.Bot.HoldReady, alive && motor.HoldReady);
        agent.TrySet(WorldKeys.Bot.NeedRotate, alive && motor.NeedRotate);
    }
}
