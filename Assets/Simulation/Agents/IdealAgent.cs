using System.Collections.Generic;
using AstraBricks.Core;

namespace AstraBricks.Simulation
{
    /// <summary>
    /// Reference agent: always under the ball, with an optional aim wobble.
    /// Rigid teleports the paddle, which gives the lower bound of the level difficulty;
    /// without it the paddle still follows the game smoothing curve like the real one.
    /// </summary>
    public sealed class IdealAgent : IAgent
    {
        readonly bool rigid;
        readonly float jitterAmplitude;
        readonly float jitterPeriod;

        Rng rng;
        float jitter;
        float jitterTimer;

        public IdealAgent(bool rigid, float jitterAmplitude = 0f, float jitterPeriod = 0.15f)
        {
            this.rigid = rigid;
            this.jitterAmplitude = jitterAmplitude;
            this.jitterPeriod = jitterPeriod > 0.01f ? jitterPeriod : 0.15f;
        }

        public string Name => rigid ? "robot" : "ideal";

        public void Reset(SimWorld world, Rng rng)
        {
            this.rng = rng;
            jitter = 0f;
            jitterTimer = 0f;
        }

        public void Update(SimWorld world, IList<BallSim> balls, float dt)
        {
            if (balls == null || balls.Count == 0) return;

            UpdateJitter(dt);

            BallSim ball = AgentSight.PickBall(world, balls);
            float target = ball.Position.X + jitter;

            if (rigid) world.Paddle.SetInstantly(target, world.Field);
            else world.Paddle.MoveTowards(target, dt, world.Field);
        }

        void UpdateJitter(float dt)
        {
            if (jitterAmplitude <= 0f) return;

            jitterTimer += dt;
            if (jitterTimer < jitterPeriod) return;

            jitterTimer = 0f;
            jitter = rng != null ? rng.Range(-jitterAmplitude, jitterAmplitude) : 0f;
        }
    }
}
