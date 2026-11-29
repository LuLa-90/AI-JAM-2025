using System.Collections;
using Unity.MLAgents;
using UnityEngine;

/// <summary>
/// Schová svoj objekt (napr. galériu s automatmi), keď beží tréning s pripojeným trénerom.
/// V turnaji, vo validácii aj v scéne arény ostane viditeľný.
/// Ozdoby tak nespomaľujú tréning (v TrainingScene je až 5 arén naraz).
/// Robotov sa nedotýka – iba skryje ozdoby.
/// </summary>
public class KasinoSkryPriTreningu : MonoBehaviour
{
    IEnumerator Start()
    {
        // počkáme pár snímok, kým roboty spustia ML-Agents a pripoja sa k trénerovi
        for (int i = 0; i < 5; i++)
        {
            if (Academy.IsInitialized && Academy.Instance.IsCommunicatorOn)
            {
                gameObject.SetActive(false);
                yield break;
            }
            yield return null;
        }
    }
}
