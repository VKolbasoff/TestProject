using TMPro;
using UnityEngine;

namespace AstraBricks.SlideTest
{
    /// <summary>
    /// Switches the slide sandbox between its tests with one button at the top of the screen.
    /// Test 1 is the sliding field, test 2 is the wall whose bricks shake loose and fall, test 3 is a stub.
    /// </summary>
    public class SlideTestSwitcher : MonoBehaviour
    {
        [Tooltip("Test roots in order: shown one at a time, the rest are switched off.")]
        public GameObject[] tests;

        [Tooltip("Label on the switch button, shows the number of the running test.")]
        public TMP_Text label;

        int current;

        public int Current => current;

        void Start()
        {
            Show(current);
        }

        /// <summary>Moves to the next test, wrapping around to the first one.</summary>
        public void Next()
        {
            if (tests == null || tests.Length == 0) return;
            Show((current + 1) % tests.Length);
        }

        public void Show(int index)
        {
            if (tests == null || tests.Length == 0) return;

            current = Mathf.Clamp(index, 0, tests.Length - 1);
            for (int i = 0; i < tests.Length; i++)
            {
                if (tests[i] == null) continue;
                bool on = i == current;
                if (tests[i].activeSelf != on) tests[i].SetActive(on);
            }

            if (label != null) label.text = (current + 1).ToString();
        }
    }
}
