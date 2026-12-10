using Game;
using UniHTN;

public sealed class RoundSense : Sensor
{
    protected override void OnUpdateWorldState(in SensorAgent agent)
    {
        agent.TrySet(WorldKeys.Bot.RoundLive, MatchWorld.Live);
    }
}
