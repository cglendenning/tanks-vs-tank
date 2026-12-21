using System;
using System.Collections.Generic;
using Firebase;
using Firebase.Analytics;
using Firebase.Extensions;
using TreadShred.Analytics;
using UnityEngine;

public static class TreadShredAnalytics
{
    private static readonly AnalyticsDispatcher dispatcher = new AnalyticsDispatcher(Send, Debug.LogWarning);

    private static readonly Dictionary<string, string> pendingProperties = new Dictionary<string, string>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Initialize()
    {
        FirebaseApp.CheckAndFixDependenciesAsync().ContinueWithOnMainThread(task =>
        {
            if (task.IsFaulted || task.Result != DependencyStatus.Available)
            {
                Debug.LogWarning("[Analytics] Firebase unavailable: " + (task.Exception?.Message ?? task.Result.ToString()));
                return;
            }
            FirebaseAnalytics.SetAnalyticsCollectionEnabled(true);
            Debug.Log("[Analytics] Firebase ready; sending " + dispatcher.Queued + " queued events");
            dispatcher.MarkReady();
            foreach (var property in pendingProperties)
                ApplyUserProperty(property.Key, property.Value);
            pendingProperties.Clear();
        });
    }

    public static void Log(AnalyticsEvent analyticsEvent)
    {
        dispatcher.Log(analyticsEvent);
    }

    public static void SetUserProperty(string name, string value)
    {
        if (!dispatcher.Ready)
        {
            pendingProperties[name] = value;
            return;
        }
        ApplyUserProperty(name, value);
    }

    private static void ApplyUserProperty(string name, string value)
    {
        try
        {
            FirebaseAnalytics.SetUserProperty(name, value);
        }
        catch (Exception error)
        {
            Debug.LogWarning("[Analytics] user property " + name + " failed: " + error.Message);
        }
    }

    private static void Send(AnalyticsEvent analyticsEvent)
    {
        var source = analyticsEvent.Parameters;
        var parameters = new Parameter[source.Count];
        var index = 0;
        foreach (var entry in source)
            parameters[index++] = ToParameter(entry);
        FirebaseAnalytics.LogEvent(analyticsEvent.Name, parameters);
    }

    private static Parameter ToParameter(KeyValuePair<string, object> entry)
    {
        switch (entry.Value)
        {
            case long number:
                return new Parameter(entry.Key, number);
            case double fraction:
                return new Parameter(entry.Key, fraction);
            default:
                return new Parameter(entry.Key, Convert.ToString(entry.Value));
        }
    }
}
