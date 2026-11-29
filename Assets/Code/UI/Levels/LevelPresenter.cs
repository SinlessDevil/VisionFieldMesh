using System.Globalization;
using Code.Levels;
using Code.VisionCone.Factory;
using TMPro;
using UnityEngine;

namespace Code.UI.Levels
{
    public class LevelPresenter
    {
        private const float DefaultMoveSpeed = 1f;
        private const float MinMoveSpeed = 0.1f;

        private readonly ILevelController _levelController;

        public LevelPresenter(
            ILevelController levelController)
        {
            _levelController = levelController;
        }

        public void OnPlayLevel(VisionType visionType, float moveSpeed)
        {
            _levelController.PlayLevel(visionType, moveSpeed);
        }

        public VisionType GetVisionTypeFromInput(TMP_Dropdown levelDropdown)
        {
            int selectedIndex = levelDropdown.value;
            VisionType selectedType = (VisionType)selectedIndex;
            return selectedType;
        }

        public float GetMoveSpeedFromInput(TMP_InputField inputField)
        {
            string text = inputField.text.Replace(',', '.');

            if (float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float moveSpeed))
            {
                return Mathf.Max(MinMoveSpeed, moveSpeed);
            }

            Debug.LogWarning($"Invalid move speed input. Defaulting to {DefaultMoveSpeed}.");
            return DefaultMoveSpeed;
        }
    }
}
