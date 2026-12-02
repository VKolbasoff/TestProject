using AstraBricks.Core;

namespace AstraBricks.Simulation
{
    /// <summary>Something that moves the paddle. The simulator only knows this interface.</summary>
    public interface IAgent
    {
        string Name { get; }

        void Reset(SimWorld world, Rng rng);

        /// <summary>Called once per simulated frame, before the ball step.</summary>
        void Update(SimWorld world, BallSim ball, float dt);
    }
}
