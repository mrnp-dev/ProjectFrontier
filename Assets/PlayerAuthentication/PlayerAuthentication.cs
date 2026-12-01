using System;
using System.Threading.Tasks;
using ProjectFrontier.Net;
using Unity.Services.Authentication;
using Unity.Services.Core;
using UnityEngine;

// Added by `unity projects create`. Signs the player in anonymously before the
// first scene loads, so every service call has a player ID. The player sees
// nothing, and the account can be upgraded to a real sign-in later.
public static class PlayerAuthentication
{
    static TaskCompletionSource<bool> signedIn = new TaskCompletionSource<bool>();

    // True once the player is signed in, false when sign-in failed. Await it
    // before calling another Unity Gaming Service. It stays pending until the
    // sign-in finishes, whichever startup code reads it first.
    public static Task<bool> SignedIn => signedIn.Task;

    // #159: set by the Pause screen's Sign out. While set, nothing signs in again on its own; the startup gate's Retry clears it.
    // Cloud writes await SignedIn, which is completed false by SignOut, so nothing is written to the cloud until the next sign-in.
    public static bool SignedOutByUser { get; private set; }

    public static void SignOut()
    {
        SignedOutByUser = true;
        var done = new TaskCompletionSource<bool>();
        done.TrySetResult(false);
        signedIn = done;
        try
        {
            // clearCredentials: false keeps the anonymous session token, so signing in again resumes the SAME player
            // (and therefore the same Cloud Save data). Clearing it would orphan the cloud save under a new player ID.
            if (UnityServices.State == ServicesInitializationState.Initialized && AuthenticationService.Instance.IsSignedIn)
                AuthenticationService.Instance.SignOut(false);
        }
        catch (Exception e) { Debug.LogWarning($"Sign out failed: {e.Message}"); }
    }

    public static void ClearSignedOut() => SignedOutByUser = false;

    // A new task for each Play session, ahead of every BeforeSceneLoad
    // callback, including when domain reload is off.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetForPlaySession()
    {
        signedIn = new TaskCompletionSource<bool>();
        SignedOutByUser = false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static async void SignInAtStartup()
    {
        var pending = signedIn;
        pending.TrySetResult(await SignInAsync());
    }

    // Online-only (#37): the startup gate's Retry button signs in again when
    // the first attempt failed (e.g. the game was launched in airplane mode).
    // Returns the existing result when already signed in.
    public static async Task<bool> RetrySignInAsync()
    {
        SignedOutByUser = false;
        var current = signedIn;
        if (current.Task.IsCompleted && current.Task.Result) return true;
        if (!current.Task.IsCompleted) return await current.Task;
        var retry = new TaskCompletionSource<bool>();
        signedIn = retry;
        retry.TrySetResult(await SignInAsync());
        return await retry.Task;
    }

    static async Task<bool> SignInAsync()
    {
        try
        {
            // Also while another startup callback is initializing: a second
            // call waits for that initialization instead of starting one.
            if (UnityServices.State != ServicesInitializationState.Initialized)
            {
                await UnityServices.InitializeAsync();
            }
            if (!AuthenticationService.Instance.IsSignedIn)
            {
                await AuthenticationService.Instance.SignInAnonymouslyAsync();
            }
            Debug.Log($"Signed in anonymously as player {AuthenticationService.Instance.PlayerId}");
            ConnectionReports.Success(ConnectionSource.Auth);
            return true;
        }
        catch (Exception e)
        {
            // Online-only (#37): the startup gate shows the retry screen and
            // calls RetrySignInAsync.
            ConnectionReports.Failure(ConnectionSource.Auth, e.Message);
            Debug.LogWarning($"Anonymous sign-in failed: {e.Message}");
            return false;
        }
    }
}
