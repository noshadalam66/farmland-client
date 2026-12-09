using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using FarmLand.Empire.Networking;
using UnityEngine.UIElements;

namespace FarmLand.Empire.Prototype
{
    public sealed partial class StarterFarmScreen
    {
        private Foldout leaderboardPanel;
        private Label leaderboardStatus;
        private Label personalRank;
        private ScrollView leaderboardRows;
        private Button leaderboardVisibility;
        private DropdownField leaderboardCategory;
        private DropdownField leaderboardPeriod;
        private DropdownField leaderboardScope;
        private Button previousRankingPeriod;
        private Button currentRankingPeriod;
        private DateTime? rankingAnchor;
        private static readonly string[] PeriodCodes = { "live", "weekly", "monthly", "seasonal" };
        private static readonly string[] CategoryCodes = { null, "empire", "wealth", "farming", "livestock", "industry", "city", "sustainability" };
        private HarvestLeaderboard displayedLeaderboard;

        private void BuildLeaderboardPanel()
        {
            leaderboardPanel = new Foldout { text = "Leaderboards", value = false };
            BindLabel(value => leaderboardPanel.text = value, "Leaderboards", "Clasificaciones");
            controls.Add(leaderboardPanel);
            leaderboardStatus = new Label();
            leaderboardStatus.style.whiteSpace = WhiteSpace.Normal;
            leaderboardPanel.Add(leaderboardStatus);
            leaderboardCategory = new DropdownField("Category", new List<string> {
                "Harvest count", "Overall Empire", "Wealthiest Empire", "Top Farmer", "Livestock Master",
                "Industrialist", "City Builder", "Sustainable Empire"
            }, 0);
            leaderboardCategory.RegisterValueChangedCallback(_ =>
            {
                rankingAnchor = null;
                UpdateLeaderboardPeriodControls();
                StartCoroutine(RefreshLeaderboard(null));
            });
            leaderboardPanel.Add(leaderboardCategory);
            leaderboardScope = new DropdownField("Scope", new List<string> { "Global", "My world region" }, 0);
            leaderboardScope.RegisterValueChangedCallback(_ => StartCoroutine(RefreshLeaderboard(null)));
            leaderboardPanel.Add(leaderboardScope);
            leaderboardPeriod = new DropdownField("Period", new List<string> { "Live", "Weekly", "Monthly", "Seasonal" }, 0);
            leaderboardPeriod.RegisterValueChangedCallback(_ =>
            {
                rankingAnchor = null;
                UpdateLeaderboardPeriodControls();
                StartCoroutine(RefreshLeaderboard(null));
            });
            previousRankingPeriod = new Button(ShowPreviousRankingPeriod) { text = "Previous period" };
            currentRankingPeriod = new Button(() =>
            {
                if (busy) return;
                rankingAnchor = null;
                StartCoroutine(RefreshLeaderboard(null));
            }) { text = "Current period" };
            leaderboardPanel.Add(leaderboardPeriod);
            leaderboardPanel.Add(previousRankingPeriod);
            leaderboardPanel.Add(currentRankingPeriod);
            UpdateLeaderboardPeriodControls();
            leaderboardVisibility = new Button(ChangeLeaderboardVisibility);
            leaderboardPanel.Add(leaderboardVisibility);
            leaderboardPanel.Add(new Button(() => StartCoroutine(RefreshLeaderboard(null))) { text = "Refresh rankings" });
            personalRank = new Label();
            personalRank.style.whiteSpace = WhiteSpace.Normal;
            leaderboardPanel.Add(personalRank);
            leaderboardRows = new ScrollView();
            leaderboardRows.style.maxHeight = 180;
            leaderboardPanel.Add(leaderboardRows);
            leaderboardPanel.RegisterValueChangedCallback(change =>
            {
                if (change.target == leaderboardPanel && change.newValue && !busy && session?.SignedIn == true)
                    StartCoroutine(RefreshLeaderboard(null));
            });
            DisplayLeaderboard(null);
        }

        private void UpdateLeaderboardPeriodControls()
        {
            bool empire = leaderboardCategory.index > 0;
            bool historic = empire && leaderboardPeriod.index > 0;
            leaderboardScope.style.display = empire ? DisplayStyle.Flex : DisplayStyle.None;
            leaderboardScope.SetEnabled(!busy);
            leaderboardPeriod.style.display = empire ? DisplayStyle.Flex : DisplayStyle.None;
            previousRankingPeriod.style.display = historic ? DisplayStyle.Flex : DisplayStyle.None;
            currentRankingPeriod.style.display = historic && rankingAnchor.HasValue ? DisplayStyle.Flex : DisplayStyle.None;
            leaderboardCategory.SetEnabled(!busy);
            leaderboardPeriod.SetEnabled(!busy);
            previousRankingPeriod.SetEnabled(!busy);
            currentRankingPeriod.SetEnabled(!busy);
        }

        private void ShowPreviousRankingPeriod()
        {
            if (busy || leaderboardPeriod.index <= 0) return;
            DateTime date = rankingAnchor ?? farm?.ServerTime.UtcDateTime ?? DateTime.UtcNow;
            rankingAnchor = leaderboardPeriod.index switch
            {
                1 => date.AddDays(-7),
                2 => date.AddMonths(-1),
                _ => date.AddMonths(-3),
            };
            StartCoroutine(RefreshLeaderboard(null));
        }

        private void ChangeLeaderboardVisibility()
        {
            if (busy || displayedLeaderboard == null) return;
            StartCoroutine(RefreshLeaderboard(!displayedLeaderboard.Enabled));
        }

        private IEnumerator RefreshLeaderboard(bool? enabled)
        {
            if (busy || session?.SignedIn != true) yield break;
            busy = true;
            UpdateLeaderboardPeriodControls();
            string category = CategoryCodes[Math.Max(0, leaderboardCategory.index)];
            string period = PeriodCodes[Math.Max(0, leaderboardPeriod.index)];
            string date = rankingAnchor?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            Render();
            leaderboardStatus.text = enabled.HasValue ? "Saving visibility…" : "Loading rankings…";

            try
            {
                if (enabled.HasValue)
                {
                    long saved = 0;
                    yield return WithAccountToken((token, result) =>
                        api.SetLeaderboardVisibility(token, enabled.Value, result), value => saved = value);
                    if (saved != 204)
                    {
                        DisplayLeaderboard(null);
                        leaderboardStatus.text = "Could not confirm visibility. Refresh to check the saved setting.";
                        yield break;
                    }
                }

                HarvestLeaderboard board = null;
                yield return WithAccountToken((token, result) =>
                    api.LoadHarvestLeaderboard(token, (code, value) => { board = value; result(code); }, category, period, date, leaderboardScope.index == 1), _ => { });
                DisplayLeaderboard(board);
                if (board == null)
                    leaderboardStatus.text = "Rankings unavailable. Refresh to try again.";
            }
            finally
            {
                busy = false;
                UpdateLeaderboardPeriodControls();
                Render();
            }
        }

        private IEnumerator WithAccountToken(Func<string, Action<long>, IEnumerator> request, Action<long> complete)
        {
            for (int attempt = 0; attempt < 2; attempt++)
            {
                string token = null;
                yield return session.GetToken(attempt == 1, value => token = value);
                if (token == null) break;
                long statusCode = 0;
                yield return request(token, value => statusCode = value);
                if (statusCode == 401 && attempt == 0) continue;
                complete(statusCode);
                yield break;
            }

            complete(401);
        }

        private void DisplayLeaderboard(HarvestLeaderboard board)
        {
            displayedLeaderboard = board;
            leaderboardRows.Clear();
            personalRank.text = string.Empty;
            leaderboardVisibility.style.display = board == null ? DisplayStyle.None : DisplayStyle.Flex;
            if (board == null)
            {
                leaderboardStatus.text = string.Empty;
                return;
            }

            leaderboardStatus.text = board.Enabled
                ? Translate("Your scores can appear under a generated farm name.", "Tus puntuaciones pueden aparecer con un nombre de granja generado.")
                : Translate("Your farm is hidden. Join to share your scores under a generated name.", "Tu granja está oculta. Únete para compartir tus puntuaciones con un nombre generado.");
            if (!string.IsNullOrEmpty(board.SnapshotDay)) leaderboardStatus.text += $" Snapshot {board.SnapshotDay} UTC.";
            else if (leaderboardCategory.index > 0 && leaderboardPeriod.index > 0)
                leaderboardStatus.text += Translate(" No published snapshot for this period.", " No hay una clasificación publicada para este período.");
            if (board.Scope == "region" && string.IsNullOrEmpty(board.RegionId))
                leaderboardStatus.text += Translate(" Generate a world in a supported region to join regional rankings.", " Genera un mundo en una región compatible para participar en la clasificación regional.");
            leaderboardVisibility.text = board.Enabled ? Translate("Hide my farm", "Ocultar mi granja") : Translate("Join leaderboard", "Unirme a la clasificación");
            if (board.YourRank != null) personalRank.text = Translate($"Your rank: {RankLabel(board.YourRank)}", $"Tu posición: {RankLabel(board.YourRank)}");
            else if (board.Enabled) personalRank.text = Translate("No personal rank for this category yet.", "Aún no tienes una posición en esta categoría.");

            if (board.Breakdown?.Length > 0)
            {
                leaderboardRows.Add(new Label(Translate("Your empire score breakdown", "Desglose de tu puntuación")));
                foreach (ScoreComponent component in board.Breakdown)
                    leaderboardRows.Add(new Label($"{component.Category} · {component.Score:N0} points · {component.Weight}% weight"));
            }

            if (board.Entries.Length == 0) leaderboardRows.Add(new Label(Translate("No ranked farms yet.", "Aún no hay granjas clasificadas.")));
            foreach (HarvestRank entry in board.Entries)
            {
                leaderboardRows.Add(new Label(RankLabel(entry) + (entry.IsYou ? Translate(" · You", " · Tú") : string.Empty)));
                if (!entry.IsYou && !string.IsNullOrEmpty(entry.PublicId) && !string.IsNullOrEmpty(board.Category))
                    leaderboardRows.Add(new Button(() => StartCoroutine(ReportRanking(board, entry)))
                    {
                        text = Translate($"Report suspicious score for {entry.Name}", $"Informar de una puntuación sospechosa de {entry.Name}")
                    });
            }
        }

        private IEnumerator ReportRanking(HarvestLeaderboard board, HarvestRank entry)
        {
            if (busy || session?.SignedIn != true || displayedLeaderboard != board) yield break;
            busy = true;
            UpdateLeaderboardPeriodControls();
            Render();
            leaderboardStatus.text = Translate("Sending report…", "Enviando informe…");
            try
            {
                long statusCode = 0;
                yield return WithAccountToken((token, result) =>
                    api.ReportLeaderboardScore(token, entry.PublicId, board.Category, result), value => statusCode = value);
                if (displayedLeaderboard == board)
                    leaderboardStatus.text = statusCode == 204 ? $"Report received for {entry.Name}."
                        : "Could not send report. Refresh rankings and try again.";
            }
            finally
            {
                busy = false;
                UpdateLeaderboardPeriodControls();
                Render();
            }
        }

        private static string RankLabel(HarvestRank entry) =>
            entry.Score.HasValue ? $"#{entry.Rank} {entry.Name} · {entry.Score.Value:N0} points"
                : $"#{entry.Rank} {entry.Name} · {entry.Harvests} harvests";

        private void ClearLeaderboard()
        {
            if (leaderboardPanel == null) return;
            leaderboardPanel.SetValueWithoutNotify(false);
            rankingAnchor = null;
            UpdateLeaderboardPeriodControls();
            DisplayLeaderboard(null);
        }
    }
}
