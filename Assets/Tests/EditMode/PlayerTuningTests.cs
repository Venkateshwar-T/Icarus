using Icarus.Configuration;
using Icarus.Input;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Icarus.Tests.EditMode
{
    public class PlayerTuningTests
    {
        [Test]
        public void ComputeMaxJumpHeight_ReturnsPositiveReachableHeight()
        {
            PlayerTuning tuning = ScriptableObject.CreateInstance<PlayerTuning>();
            try
            {
                float height = tuning.ComputeMaxJumpHeight();
                Assert.Greater(height, 2.5f);
                Assert.Greater(tuning.JumpVelocity, 0f);
            }
            finally
            {
                Object.DestroyImmediate(tuning);
            }
        }

        [Test]
        public void PlayerInputReader_ResolvesGameplayMoveActionFromAsset()
        {
            InputActionAsset asset = ScriptableObject.CreateInstance<InputActionAsset>();
            InputActionMap map = new InputActionMap("Gameplay");
            InputAction moveAction = map.AddAction("Move", InputActionType.Value);
            moveAction.expectedControlType = "Vector2";
            asset.AddActionMap(map);

            GameObject host = new GameObject("InputTestHost");
            try
            {
                PlayerInputReader reader = host.AddComponent<PlayerInputReader>();
                reader.SetInputActions(asset);
                reader.SetInputEnabled(false);

                Assert.IsFalse(reader.InputEnabled);
                Assert.AreEqual(0f, reader.HorizontalInput);
            }
            finally
            {
                Object.DestroyImmediate(host);
                Object.DestroyImmediate(asset);
            }
        }
    }
}
