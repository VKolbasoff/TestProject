using System.Collections.Generic;
using AstraBricks.Core;

namespace AstraBricks.Simulation
{
    /// <summary>Something that moves the paddle. The simulator only knows this interface.</summary>
    public interface IAgent
    {
        string Name { get; }

        void Reset(SimWorld world, Rng rng);

        /// <summary>Called once per simulated frame, before the balls step. Multiball gives several balls.</summary>
        void Update(SimWorld world, IList<BallSim> balls, float dt);
    }
}
