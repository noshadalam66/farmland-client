using System;
using System.Collections;
using UnityEngine;

namespace FarmLand.Empire.Prototype
{
    public sealed partial class StarterFarmScreen
    {
        private const string AnalyticsPreference = "farmland.optional_usage_and_diagnostics";
        private const string AnalyticsStartDay = "farmland.analytics_start_day";
        private const string AnalyticsRetention = "farmland.analytics_retention";
        private const string MilestonePrefix = "farmland.analytics_milestone.";
        private static readonly string[] MilestoneEvents =
        {
            "starter_parcel_acquired", "first_plant", "first_harvest", "first_sale", "terrain_opened"
        };
        private bool reportedFarmOpened;
        private bool frameRateReported;
        private bool exceptionPending;
        private bool exceptionReported;
        private float sampledFrameTime;
        private int sampledFrames;

        private static string TelemetryPlatform => Application.platform switch
        {
            RuntimePlatform.WebGLPlayer => "web",
            RuntimePlatform.Android => "android",
            RuntimePlatform.IPhonePlayer => "ios",
            _ => null,
        };

        private static bool UsageCountsEnabled => PlayerPrefs.GetInt(AnalyticsPreference) != 0;
        private bool CanReportUsage => UsageCountsEnabled && TelemetryPlatform != null && session?.SignedIn == true;

        private void ChangeUsageConsent(bool enabled)
        {
            PlayerPrefs.SetInt(AnalyticsPreference, enabled ? 1 : 0);
            if (!enabled)
            {
                PlayerPrefs.DeleteKey(AnalyticsStartDay);
                PlayerPrefs.DeleteKey(AnalyticsRetention);
                foreach (string milestone in MilestoneEvents) PlayerPrefs.DeleteKey(MilestonePrefix + milestone);
            }
            PlayerPrefs.Save();
            ResetUsageSession();
            if (enabled && farm != null) RecordFarmUsage(farm.ServerTime);
        }

        private void ResetUsageSession()
        {
            reportedFarmOpened = false;
            exceptionPending = false;
            exceptionReported = false;
            frameRateReported = false;
            sampledFrames = 0;
            sampledFrameTime = 0;
        }

        private void NoteRuntimeException(string message, string stack, LogType type)
        {
            if (type == LogType.Exception && CanReportUsage && !exceptionReported)
                exceptionPending = true;
        }

        private void SampleClientUsage()
        {
            if (!CanReportUsage || farm == null) return;
            if (exceptionPending && !exceptionReported)
            {
                exceptionPending = false;
                exceptionReported = true;
                StartCoroutine(ReportUsage("runtime_exception"));
            }
            if (frameRateReported || !Application.isFocused || Time.unscaledDeltaTime <= 0f) return;
            if (Time.unscaledDeltaTime > 1f)
            {
                sampledFrames = 0;
                sampledFrameTime = 0;
                return;
            }
            sampledFrameTime += Time.unscaledDeltaTime;
            sampledFrames++;
            if (sampledFrameTime < 10f) return;
            frameRateReported = true;
            float fps = sampledFrames / sampledFrameTime;
            StartCoroutine(ReportUsage(fps < 25f ? "frame_rate_under_25" : fps < 45f ? "frame_rate_25_to_44" : "frame_rate_45_plus"));
        }

        private void RecordFarmUsage(DateTimeOffset serverTime)
        {
            if (!CanReportUsage) return;
            if (!reportedFarmOpened)
            {
                reportedFarmOpened = true;
                StartCoroutine(ReportUsage("farm_opened"));
            }

            int today = (int)(serverTime.ToUnixTimeSeconds() / 86_400);
            int start = PlayerPrefs.GetInt(AnalyticsStartDay, today);
            if (!PlayerPrefs.HasKey(AnalyticsStartDay))
            {
                PlayerPrefs.SetInt(AnalyticsStartDay, start);
                PlayerPrefs.Save();
            }
            int days = today - start;
            int flag = days switch { 1 => 1, 7 => 2, 30 => 4, _ => 0 };
            int sent = PlayerPrefs.GetInt(AnalyticsRetention);
            if (flag == 0 || (sent & flag) != 0) return;
            PlayerPrefs.SetInt(AnalyticsRetention, sent | flag);
            PlayerPrefs.Save();
            StartCoroutine(ReportUsage(days == 1 ? "returned_day_1" : days == 7 ? "returned_day_7" : "returned_day_30"));
        }

        private void RecordUsageMilestone(string eventName)
        {
            if (eventName == null || !CanReportUsage) return;
            string key = MilestonePrefix + eventName;
            if (PlayerPrefs.GetInt(key) != 0) return;
            PlayerPrefs.SetInt(key, 1);
            PlayerPrefs.Save();
            StartCoroutine(ReportUsage(eventName));
        }

        private IEnumerator ReportUsage(string eventName)
        {
            var currentSession = session;
            if (!CanReportUsage) yield break;
            string token = null;
            yield return currentSession.GetToken(false, value => token = value);
            if (token != null && ReferenceEquals(session, currentSession) && CanReportUsage)
                yield return api.ReportUsage(token, TelemetryPlatform, eventName);
        }
    }
}
