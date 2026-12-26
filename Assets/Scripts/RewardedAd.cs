using System.Collections;
using UnityEngine;

// GRUDGE - Rewarded ad used by the revive screen.
//
// FOR NOW THIS IS A PLACEHOLDER: it pretends an ad plays for a few seconds, then gives
// the reward. No real ad is shown and no SDK is needed.
//
// To hook up the real CrazyGames rewarded ad later, replace the body of Show() with the
// SDK call, and call onRewarded when the ad finishes or onFailed on an error. With the
// CrazyGames Unity SDK that is roughly:
//
//   CrazySDK.Ad.RequestAd(CrazyAdType.Rewarded,
//       () => { IsPlaying = true; AudioListener.pause = true; },               // ad started
//       err => { IsPlaying = false; AudioListener.pause = false; onFailed?.Invoke(); },
//       () => { IsPlaying = false; AudioListener.pause = false; onRewarded?.Invoke(); });
//
// The game is already paused (timeScale 0) while the revive screen is up, so nothing
// else needs to change.
public static class RewardedAd
{
    public static bool IsPlaying { get; private set; }
    public static float PlaceholderSecondsLeft { get; private set; }

    // host runs the placeholder countdown (any active MonoBehaviour, e.g. the GameManager).
    public static void Show(MonoBehaviour host, float placeholderSeconds, System.Action onRewarded, System.Action onFailed)
    {
        if (IsPlaying || host == null) { onFailed?.Invoke(); return; }
        host.StartCoroutine(Placeholder(placeholderSeconds, onRewarded));
    }

    static IEnumerator Placeholder(float seconds, System.Action onRewarded)
    {
        IsPlaying = true;
        AudioListener.pause = true;   // web portals require game sound to stop during ads
        PlaceholderSecondsLeft = seconds;
        while (PlaceholderSecondsLeft > 0f)
        {
            PlaceholderSecondsLeft -= Time.unscaledDeltaTime;   // the game is paused, so use real time
            yield return null;
        }
        PlaceholderSecondsLeft = 0f;
        AudioListener.pause = false;
        IsPlaying = false;
        onRewarded?.Invoke();
    }

    // Safety: if the scene reloads mid-ad, don't leave the sound paused.
    public static void ResetState()
    {
        if (IsPlaying) AudioListener.pause = false;
        IsPlaying = false;
        PlaceholderSecondsLeft = 0f;
    }
}
