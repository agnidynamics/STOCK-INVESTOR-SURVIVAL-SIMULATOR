using System;
using System.Globalization;
using System.IO;
using StockSim.Core.Persistence;
using StockSim.Runtime.Household;
using StockSim.Runtime.Session;
using UnityEditor;
using UnityEngine;

namespace StockSim.Editor
{
    /// <summary>
    /// Debug utility for inspecting and modifying Cash/Loan in the persistent save JSON
    /// and pushing live debug overrides into active Play Mode sessions (SDD v1.3 §9.2).
    /// </summary>
    public sealed class SaveFileDebugWindow : EditorWindow
    {
        private double _cashInHand = 5000.00d;
        private double _remainingLoan = 10000.00d;

        private string _summaryDay = "-";
        private string _summaryDate = "-";
        private string _summaryWifeMood = "-";
        private string _summaryDaughterMood = "-";
        private string _summarySchema = "-";
        private string _statusMessage = string.Empty;

        [MenuItem("Tools/Stock Investor/Save File Debug Utility")]
        public static void OpenWindow()
        {
            var win = GetWindow<SaveFileDebugWindow>("Save File Debug Utility");
            win.minSize = new Vector2(460f, 380f);
            win.ReloadFromDisk();
            win.Show();
        }

        private void OnEnable()
        {
            ReloadFromDisk();
        }

        private void OnGUI()
        {
            string savePath = MarketSessionController.DefaultSaveFilePath;
            bool exists = File.Exists(savePath);

            EditorGUILayout.Space(8f);
            EditorGUILayout.LabelField("Runtime Save File", EditorStyles.boldLabel);
            EditorGUILayout.SelectableLabel(savePath, EditorStyles.textField, GUILayout.Height(22f));

            using (new EditorGUILayout.HorizontalScope())
            {
                Color prevColor = GUI.color;
                GUI.color = exists ? new Color(0.55f, 0.95f, 0.65f) : new Color(1.0f, 0.68f, 0.45f);
                EditorGUILayout.LabelField("Status:", exists ? "Exists" : "Missing", EditorStyles.boldLabel);
                GUI.color = prevColor;

                if (GUILayout.Button("Reveal in Explorer / Finder", GUILayout.Width(190f)))
                {
                    if (exists)
                    {
                        EditorUtility.RevealInFinder(savePath);
                    }
                    else
                    {
                        EditorUtility.RevealInFinder(Application.persistentDataPath);
                    }
                }
            }

            EditorGUILayout.Space(8f);
            EditorGUILayout.LabelField("Save Summary (Read-Only)", EditorStyles.boldLabel);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField("Day", _summaryDay);
                EditorGUILayout.LabelField("Date", _summaryDate);
                EditorGUILayout.LabelField("Wife Mood", _summaryWifeMood);
                EditorGUILayout.LabelField("Daughter Mood", _summaryDaughterMood);
                EditorGUILayout.LabelField("Save Schema Version", _summarySchema);
            }

            EditorGUILayout.Space(8f);
            EditorGUILayout.LabelField("Editable Debug Overrides", EditorStyles.boldLabel);
            _cashInHand = EditorGUILayout.DoubleField("Cash in Hand ($)", _cashInHand);
            _remainingLoan = EditorGUILayout.DoubleField("Remaining Loan ($)", _remainingLoan);

            EditorGUILayout.Space(10f);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Reload from Disk", GUILayout.Height(28f)))
                {
                    ReloadFromDisk();
                }

                if (GUILayout.Button("Apply Cash & Loan to Save File", GUILayout.Height(28f)))
                {
                    ApplyCashAndLoan();
                }
            }

            EditorGUILayout.Space(6f);
            Color oldBg = GUI.backgroundColor;
            GUI.backgroundColor = new Color(0.95f, 0.45f, 0.45f);
            if (GUILayout.Button("Reset Save File", GUILayout.Height(28f)))
            {
                ResetSaveFile();
            }
            GUI.backgroundColor = oldBg;

            if (!string.IsNullOrEmpty(_statusMessage))
            {
                EditorGUILayout.Space(8f);
                EditorGUILayout.HelpBox(_statusMessage, MessageType.Info);
            }
        }

        public void ReloadFromDisk()
        {
            string savePath = MarketSessionController.DefaultSaveFilePath;
            if (File.Exists(savePath))
            {
                try
                {
                    string json = File.ReadAllText(savePath);
                    SaveDataDto dto = SaveLoadSerializer.Deserialize(json);
                    _cashInHand = dto.AvailableCash;
                    _remainingLoan = dto.OutstandingLoan;
                    _summaryDay = dto.Clock != null ? dto.Clock.DayNumber.ToString(CultureInfo.InvariantCulture) : "1";
                    _summaryDate = dto.Clock != null ? dto.Clock.CurrentDateIso : "2025-06-02";
                    _summaryWifeMood = dto.FamilyMood != null ? $"{dto.FamilyMood.Wife}%" : "75%";
                    _summaryDaughterMood = dto.FamilyMood != null ? $"{dto.FamilyMood.Daughter}%" : "75%";
                    _summarySchema = $"v{dto.SchemaVersion}";
                    _statusMessage = "Loaded save data from disk.";
                    return;
                }
                catch (Exception ex)
                {
                    _statusMessage = $"Failed to parse save file: {ex.Message}";
                }
            }

            // Fallback to active Play Mode session if disk file doesn't exist yet
            if (EditorApplication.isPlaying)
            {
                MarketSessionController ctrl = FindAnyObjectByType<MarketSessionController>();
                if (ctrl != null && ctrl.IsInitialized)
                {
                    var s = ctrl.Session;
                    _cashInHand = s.Financials.AvailableCash;
                    _remainingLoan = s.Financials.OutstandingLoan;
                    _summaryDay = s.Clock.DayNumber.ToString(CultureInfo.InvariantCulture);
                    _summaryDate = s.Clock.CurrentDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                    _summaryWifeMood = $"{s.FamilyMood.Wife}%";
                    _summaryDaughterMood = $"{s.FamilyMood.Daughter}%";
                    _summarySchema = "v3 (Live)";
                    _statusMessage = "Disk file missing; showing live Play Mode values.";
                    return;
                }
            }

            _summaryDay = "-";
            _summaryDate = "-";
            _summaryWifeMood = "-";
            _summaryDaughterMood = "-";
            _summarySchema = "-";
            _cashInHand = 5000.00d;
            _remainingLoan = 10000.00d;
            _statusMessage = "No save file on disk yet (defaults shown).";
        }

        public void ApplyCashAndLoan()
        {
            ApplyCashAndLoanValues(_cashInHand, _remainingLoan);
        }

        public void ApplyCashAndLoanValues(double cash, double loan)
        {
            _cashInHand = Math.Max(0.0d, Math.Round(cash, 2, MidpointRounding.AwayFromZero));
            _remainingLoan = Math.Max(0.0d, Math.Round(loan, 2, MidpointRounding.AwayFromZero));

            string savePath = MarketSessionController.DefaultSaveFilePath;
            string dir = Path.GetDirectoryName(savePath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            if (File.Exists(savePath))
            {
                string existingJson = File.ReadAllText(savePath);
                SaveDataDto dto = SaveLoadSerializer.Deserialize(existingJson);
                dto.AvailableCash = _cashInHand;
                dto.OutstandingLoan = _remainingLoan;
                File.WriteAllText(savePath, SaveLoadSerializer.Serialize(dto, prettyPrint: true));
            }
            else if (EditorApplication.isPlaying)
            {
                MarketSessionController ctrl = FindAnyObjectByType<MarketSessionController>();
                if (ctrl != null && ctrl.IsInitialized)
                {
                    ctrl.ApplyDebugCashAndLoan(_cashInHand, _remainingLoan);
                    ctrl.SaveToDisk();
                }
            }
            else
            {
                var dto = new SaveDataDto
                {
                    SchemaVersion = 3,
                    AvailableCash = _cashInHand,
                    OutstandingLoan = _remainingLoan
                };
                File.WriteAllText(savePath, SaveLoadSerializer.Serialize(dto, prettyPrint: true));
            }

            if (EditorApplication.isPlaying)
            {
                MarketSessionController ctrl = FindAnyObjectByType<MarketSessionController>();
                if (ctrl != null && ctrl.IsInitialized)
                {
                    ctrl.ApplyDebugCashAndLoan(_cashInHand, _remainingLoan);
                    PlayerHudMarketSync sync = FindAnyObjectByType<PlayerHudMarketSync>();
                    sync?.SyncAll();
                }
            }

            ReloadFromDisk();
            _statusMessage = $"Applied Cash=${_cashInHand:N2}, Loan=${_remainingLoan:N2} to save file"
                + (EditorApplication.isPlaying ? " and live Play Mode session." : ".");
        }

        public void ResetSaveFile(bool skipDialog = false)
        {
            if (!skipDialog)
            {
                bool confirmed = EditorUtility.DisplayDialog(
                    "Reset Save File",
                    "Delete the saved progress file on disk so the next run starts clean from Day 1 ($5,000 cash, $10,000 loan)?",
                    "Reset Save File",
                    "Cancel");
                if (!confirmed) return;
            }

            string savePath = MarketSessionController.DefaultSaveFilePath;
            if (File.Exists(savePath))
            {
                File.Delete(savePath);
            }

            ReloadFromDisk();
            _statusMessage = "Save file deleted. Next run starts clean from Day 1 ($5,000 cash, $10,000 loan).";
        }
    }
}
