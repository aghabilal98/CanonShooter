using System;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CannonCity
{
    /// <summary>
    /// M4, the meta on the home screen: the level badge with its XP bar, today's missions, and the locker where coins
    /// buy outfits (Profile). Panels open over the home card and close with CLOSE; nothing here runs during a match.
    /// The end card's progress line (XP, levels, missions done) is <see cref="ProgressLine"/>.
    /// </summary>
    public partial class RushHud
    {
        private TextMeshProUGUI _levelText, _xpText;
        private RectTransform _xpBar;
        private RectTransform _missionsPanel, _lockerPanel;
        private TextMeshProUGUI _missionsBody, _missionsReset, _lockerCoins;
        private readonly TextMeshProUGUI[] _missionTitles = new TextMeshProUGUI[5];
        private readonly TextMeshProUGUI[] _missionCounts = new TextMeshProUGUI[5];
        private readonly RectTransform[] _missionBars = new RectTransform[5];
        private readonly GameObject[] _missionRows = new GameObject[5];

        private sealed class OutfitTile
        {
            public Image face, top, pants, hair;
            public TextMeshProUGUI name, state;
        }

        private OutfitTile[] _tiles;

        private void BuildMeta(RectTransform card)
        {
            // Level badge, top left
            RectTransform badge = CreateGlassCard("Level", _home, new Vector2(0f, 1f), new Vector2(190f, -70f), new Vector2(330f, 86f), RushUi.Violet);
            _levelText = CreateText("Level", badge, "LEVEL 1", RushUi.Label, RushUi.Gold, TextAlignmentOptions.Left, new Vector2(0.5f, 0.5f), new Vector2(10f, 14f), new Vector2(290f, 36f), true);
            _xpBar = CreateBar("Xp", badge, new Vector2(0.5f, 0.5f), new Vector2(0f, -16f), new Vector2(290f, 12f), RushUi.Violet);
            _xpText = CreateText("XpText", badge, "", RushUi.Caption * 0.7f, RushUi.Muted, TextAlignmentOptions.Right, new Vector2(0.5f, 0.5f), new Vector2(0f, 14f), new Vector2(290f, 24f), true);

            CreateButton("Missions", card, "MISSIONS", null, RushUi.Violet, new Vector2(0.5f, 0f), new Vector2(-200f, 38f),
                new Vector2(170f, 64f), RushUi.Caption, () => OpenPanel(_missionsPanel));
            CreateButton("Locker", card, "LOCKER", null, RushUi.Orange, new Vector2(0.5f, 0f), new Vector2(200f, 38f),
                new Vector2(170f, 64f), RushUi.Caption, () => OpenPanel(_lockerPanel));

            BuildMissionsPanel();
            BuildLockerPanel();
        }

        private void OpenPanel(RectTransform panel)
        {
            _missionsPanel.gameObject.SetActive(panel == _missionsPanel);
            _lockerPanel.gameObject.SetActive(panel == _lockerPanel);
            RefreshMeta();
        }

        private void ClosePanels()
        {
            _missionsPanel.gameObject.SetActive(false);
            _lockerPanel.gameObject.SetActive(false);
        }

        // ---------------------------------------------------------------- missions

        private void BuildMissionsPanel()
        {
            _missionsPanel = CreateGlassCard("MissionsPanel", _home, new Vector2(0.5f, 0.5f), new Vector2(0f, -20f), new Vector2(680f, 470f), RushUi.Violet, true);
            CreateText("Title", _missionsPanel, "DAILY MISSIONS", RushUi.Heading, RushUi.Gold, TextAlignmentOptions.Center, new Vector2(0.5f, 1f), new Vector2(0f, -48f), new Vector2(600f, 54f), true);
            _missionsReset = CreateText("Reset", _missionsPanel, "", RushUi.Caption * 0.8f, RushUi.Muted, TextAlignmentOptions.Center, new Vector2(0.5f, 1f), new Vector2(0f, -88f), new Vector2(600f, 26f), true);
            for (int i = 0; i < _missionRows.Length; i++)
            {
                RectTransform row = CreateRect("Row" + i, _missionsPanel, new Vector2(0.5f, 1f), new Vector2(0f, -140f - i * 74f), new Vector2(600f, 66f));
                CreatePanel("Back", row, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(600f, 66f), new Color(1f, 1f, 1f, 0.06f));
                _missionTitles[i] = CreateBody("Title", row, "", RushUi.Caption, RushUi.Text, TextAlignmentOptions.Left, new Vector2(0.5f, 0.5f), new Vector2(-40f, 14f), new Vector2(500f, 28f));
                _missionCounts[i] = CreateText("Count", row, "", RushUi.Caption * 0.85f, RushUi.Gold, TextAlignmentOptions.Right, new Vector2(0.5f, 0.5f), new Vector2(0f, 14f), new Vector2(580f, 28f), true);
                _missionBars[i] = CreateBar("Bar", row, new Vector2(0.5f, 0.5f), new Vector2(0f, -16f), new Vector2(580f, 12f), RushUi.Green);
                _missionRows[i] = row.gameObject;
            }
            _missionsBody = CreateBody("Rewards", _missionsPanel, "", RushUi.Caption * 0.8f, RushUi.Muted, TextAlignmentOptions.Center, new Vector2(0.5f, 0f), new Vector2(0f, 96f), new Vector2(600f, 30f));
            CreateButton("Close", _missionsPanel, "CLOSE", null, RushUi.Blue, new Vector2(0.5f, 0f), new Vector2(0f, 46f), new Vector2(200f, 60f), RushUi.Caption, ClosePanels);
            _missionsPanel.gameObject.SetActive(false);
        }

        private void RefreshMissions()
        {
            var missions = Profile.Missions;
            int done = 0;
            for (int i = 0; i < _missionRows.Length; i++)
            {
                bool on = i < missions.Count && missions[i].Stats != null;
                if (_missionRows[i].activeSelf != on) _missionRows[i].SetActive(on);
                if (!on) continue;
                Profile.Mission m = missions[i];
                MissionStats ms = m.Stats;
                if (m.done) done++;
                _missionTitles[i].text = (m.done ? "<color=#34E07A>DONE</color>  " : "") + m.Title;
                _missionCounts[i].text = m.done ? "+" + ms.coins + " COINS  +" + ms.xp + " XP" : m.progress + " / " + ms.target + "   <size=80%>+" + ms.coins + " COINS</size>";
                SetBar(_missionBars[i], (float)m.progress / Mathf.Max(1, ms.target));
            }
            TimeSpan left = DateTime.UtcNow.Date.AddDays(1) - DateTime.UtcNow;
            _missionsReset.text = "New missions in " + (int)left.TotalHours + "h " + left.Minutes.ToString("00") + "m";
            _missionsBody.text = done == missions.Count && missions.Count > 0 ? "All done for today!" : "Progress counts at the end of each match";
        }

        // ---------------------------------------------------------------- locker

        private void BuildLockerPanel()
        {
            OutfitStats[] all = CannonSettings.Current.outfits ?? new OutfitStats[0];
            int n = Mathf.Min(all.Length, 12), cols = 3, rows = Mathf.Max(1, (n + cols - 1) / cols);
            float h = 170f + rows * 128f;
            _lockerPanel = CreateGlassCard("LockerPanel", _home, new Vector2(0.5f, 0.5f), new Vector2(0f, -10f), new Vector2(860f, h), RushUi.Orange, true);
            CreateText("Title", _lockerPanel, "LOCKER", RushUi.Heading, RushUi.Gold, TextAlignmentOptions.Center, new Vector2(0.5f, 1f), new Vector2(0f, -46f), new Vector2(600f, 54f), true);
            _lockerCoins = CreateText("Coins", _lockerPanel, "", RushUi.Caption, RushUi.Gold, TextAlignmentOptions.Center, new Vector2(0.5f, 1f), new Vector2(0f, -86f), new Vector2(600f, 28f), true);
            _tiles = new OutfitTile[n];
            for (int i = 0; i < n; i++)
            {
                int outfit = i;
                Vector2 pos = new Vector2(-270f + (i % cols) * 270f, -170f - (i / cols) * 128f);
                OutfitTile t = new OutfitTile();
                CreateButton("Outfit" + i, _lockerPanel, "", null, RushUi.GlassLight, new Vector2(0.5f, 1f), pos, new Vector2(250f, 116f), RushUi.Caption,
                    () => PickOutfit(outfit), out t.face, out _);
                RectTransform face = t.face.rectTransform;
                // Swatches: the top, the trousers and a dot of hair (Kadeo's own colours shown as his outfit's blue and grey)
                t.top = CreatePanel("Top", face, new Vector2(0f, 0.5f), new Vector2(40f, 14f), new Vector2(52f, 40f), Color.white);
                t.pants = CreatePanel("Pants", face, new Vector2(0f, 0.5f), new Vector2(40f, -26f), new Vector2(40f, 30f), Color.gray);
                t.hair = CreatePanel("Hair", face, new Vector2(0f, 0.5f), new Vector2(76f, 30f), new Vector2(18f, 18f), Color.black, true);
                t.name = CreateText("Name", face, all[i].title, RushUi.Caption, RushUi.Text, TextAlignmentOptions.Left, new Vector2(0f, 0.5f), new Vector2(170f, 16f), new Vector2(150f, 30f), true);
                t.state = CreateText("State", face, "", RushUi.Caption * 0.8f, RushUi.Gold, TextAlignmentOptions.Left, new Vector2(0f, 0.5f), new Vector2(170f, -18f), new Vector2(150f, 28f), true);
                _tiles[i] = t;
            }
            CreateButton("Close", _lockerPanel, "CLOSE", null, RushUi.Blue, new Vector2(0.5f, 0f), new Vector2(0f, 44f), new Vector2(200f, 60f), RushUi.Caption, ClosePanels);
            _lockerPanel.gameObject.SetActive(false);
        }

        private void PickOutfit(int outfit)
        {
            OutfitStats[] all = CannonSettings.Current.outfits;
            if (all == null || outfit < 0 || outfit >= all.Length) return;
            if (Profile.Owns(outfit))
            {
                Profile.Wear(outfit);
                ShowNotice("WEARING " + all[outfit].title, 1.5f);
            }
            else
            {
                string why = Profile.CannotBuy(outfit);
                if (why.Length == 0 && Profile.Buy(outfit))
                {
                    ShowNotice(all[outfit].title + " UNLOCKED!", 2f);
                    GameEvents.Track("outfit_bought", "outfit", all[outfit].title, "price", all[outfit].price);
                }
                else ShowNotice(why.StartsWith("NEED") ? "NOT ENOUGH COINS" : why.StartsWith("LEVEL") ? "UNLOCKS AT " + why : why, 1.5f);
            }
            RefreshMeta();
        }

        private void RefreshLocker()
        {
            if (_tiles == null) return;
            OutfitStats[] all = CannonSettings.Current.outfits;
            _lockerCoins.text = Coins.Total + " COINS  ·  LEVEL " + Profile.Level;
            int worn = Profile.Worn;
            for (int i = 0; i < _tiles.Length; i++)
            {
                OutfitTile t = _tiles[i];
                OutfitStats o = all[i];
                bool own = i == 0;
                t.top.color = own ? new Color(0.25f, 0.45f, 0.75f) : o.top;
                t.pants.color = own ? new Color(0.35f, 0.35f, 0.4f) : o.pants;
                t.hair.color = own ? new Color(0.2f, 0.14f, 0.1f) : o.hair;
                string why = Profile.CannotBuy(i);
                if (i == worn) { t.state.text = "WEARING"; t.state.color = RushUi.Green; }
                else if (Profile.Owns(i)) { t.state.text = "WEAR"; t.state.color = RushUi.Text; }
                else if (why.StartsWith("LEVEL")) { t.state.text = "LOCKED · " + why; t.state.color = RushUi.Muted; }
                else { t.state.text = o.price + " COINS"; t.state.color = why.Length == 0 ? RushUi.Gold : RushUi.Red; }
                t.face.color = i == worn ? RushUi.Darker(RushUi.Green, 0.55f) : RushUi.GlassLight;
            }
        }

        // ---------------------------------------------------------------- refresh and the end card

        private void RefreshMeta()
        {
            if (_levelText == null) return;
            int level = Profile.LevelOf(Profile.Xp, out int into, out int need);
            _levelText.text = "LEVEL " + level;
            bool max = level >= CannonSettings.Current.maxLevel;
            _xpText.text = max ? "MAX" : into + " / " + need + " XP";
            SetBar(_xpBar, max ? 1f : (float)into / Mathf.Max(1, need));
            if (_missionsPanel.gameObject.activeSelf) RefreshMissions();
            if (_lockerPanel.gameObject.activeSelf) RefreshLocker();
        }

        /// <summary>The end card's line for the profile: the XP the match paid, a level gained, missions done.</summary>
        private static string ProgressLine(MatchRunner runner)
        {
            MatchReward r = runner.Reward;
            if (r == null) return "";
            StringBuilder sb = new StringBuilder(128);
            sb.Append("<color=#9B6BFF><b>+").Append(r.xp).Append(" XP</b></color>");
            if (r.levelAfter > r.levelBefore) sb.Append("  <color=#FFD24A><b>LEVEL UP! ").Append(r.levelAfter).Append("</b>  +").Append(r.levelCoins).Append(" coins</color>");
            else sb.Append("  <size=80%>level ").Append(r.levelAfter).Append("</size>");
            sb.Append('\n');
            foreach (string m in r.missionsDone) sb.Append("<color=#34E07A>MISSION DONE:</color> <size=85%>").Append(m).Append("</size>\n");
            return sb.ToString();
        }
    }
}
