using Code.VisionCone;
using SinlessDevil.Vision;
using UnityEngine;

namespace Code.Players.Factory
{
    public interface IPlayerFactory
    {
        Player CreatePlayer(Vector3 position);
    }
}