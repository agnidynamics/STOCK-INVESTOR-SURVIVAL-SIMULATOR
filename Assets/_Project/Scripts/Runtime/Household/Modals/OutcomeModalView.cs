using System;
using StockSim.Core.Household;
using StockSim.Runtime.Workstation.Views;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StockSim.Runtime.Household.Modals
{
    public sealed class OutcomeModalView : MonoBehaviour
    {
        [Header("Header")]
        [SerializeField] private Image topAccent;
        [SerializeField] private Image badgeBackground;
        [SerializeField] private TMP_Text badgeLabel;
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text subtitleText;

        [Header("Summary Stats")]
        [SerializeField] private TMP_Text daysSurvivedValue;
        [SerializeField] private TMP_Text endingCashValue;
        [SerializeField] private TMP_Text portfolioValueText;
        [SerializeField] private TMP_Text loanPaidValue;
        [SerializeField] private TMP_Text finalMoodValue;
        [SerializeField] private TMP_Text extraBreakdownText;

        [Header("Actions")]
        [SerializeField] private Button continuePlayingButton;
        [SerializeField] private Button startNewRunButton;
        [SerializeField] private Button quitButton;

        private Action _onContinuePlaying;
        private Action _onStartNewRun;
        private Action _onQuit;

        public bool IsOpen => gameObject.activeSelf;
        public Button StartNewRunButton => startNewRunButton;
        public Button ContinuePlayingButton => continuePlayingButton;

        public void Initialize(Action onContinuePlaying, Action onStartNewRun, Action onQuit)
        {
            _onContinuePlaying = onContinuePlaying;
            _onStartNewRun = onStartNewRun;
            _onQuit = onQuit;

            if (continuePlayingButton != null)
            {
                continuePlayingButton.onClick.RemoveAllListeners();
                continuePlayingButton.onClick.AddListener(() => _onContinuePlaying?.Invoke());
            }
            if (startNewRunButton != null)
            {
                startNewRunButton.onClick.RemoveAllListeners();
                startNewRunButton.onClick.AddListener(() => _onStartNewRun?.Invoke());
            }
            if (quitButton != null)
            {
                quitButton.onClick.RemoveAllListeners();
                quitButton.onClick.AddListener(() => _onQuit?.Invoke());
            }

            Close();
        }

        public void Open(RunSummarySnapshot summary)
        {
            if (summary == null) return;
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            Populate(summary);
        }

        public void Close()
        {
            gameObject.SetActive(false);
        }

        private void Populate(RunSummarySnapshot summary)
        {
            bool isVictory = summary.Outcome == RunOutcomeState.VictoryLoanPaidOff;
            bool isDemoDone = summary.Outcome == RunOutcomeState.DemoCompleted;

            Color accent;
            Color badgeBg;
            string badgeTxt;
            string headline;
            string sub;

            if (isVictory)
            {
                accent = InvestorProTheme.PositiveGreen;
                badgeBg = InvestorProTheme.PositivePillBg;
                badgeTxt = "VICTORY - DEBT FREE";
                headline = "Medical Loan Completely Paid Off!";
                sub = "You balanced smart market investing with your family's well-being and cleared the entire $10,000 hospital debt.";
            }
            else if (isDemoDone)
            {
                accent = InvestorProTheme.AccentCyanBright;
                badgeBg = InvestorProTheme.BadgeSafeBg;
                badgeTxt = "MONTH 1 DEMO COMPLETE";
                headline = "You Survived Month 1!";
                sub = "You cleared the 5th household bills, navigated the 25th loan EMI, and reached Month 2 Day 1. Continue playing to pay off the full loan or start a fresh run.";
            }
            else
            {
                accent = InvestorProTheme.NegativeRed;
                badgeBg = InvestorProTheme.NegativePillBg;
                badgeTxt = "GAME OVER";
                headline = summary.DefeatReason switch
                {
                    DefeatReason.Eviction => "Evicted From Apartment",
                    DefeatReason.LoanDefault => "Medical Loan Defaulted",
                    DefeatReason.FamilyMoodCollapse => "Family Breakdown",
                    _ => "Run Ended"
                };
                sub = summary.DefeatReason switch
                {
                    DefeatReason.Eviction => $"Missed {summary.MissedBillCount} monthly household bills on the 5th. Without enough cash reserves, the landlord ended the lease.",
                    DefeatReason.LoanDefault => $"Missed {summary.MissedEmiCount} monthly 4% EMI loan payments on the 25th. The lender called in a default.",
                    DefeatReason.FamilyMoodCollapse => $"Combined family mood dropped to {summary.CombinedFamilyMood}% and overwhelmed your household.",
                    _ => "Your household could not weather this month."
                };
            }

            if (topAccent != null) topAccent.color = accent;
            if (badgeBackground != null) badgeBackground.color = badgeBg;
            if (badgeLabel != null)
            {
                badgeLabel.text = badgeTxt;
                badgeLabel.color = accent;
            }
            if (titleText != null) titleText.text = headline;
            if (subtitleText != null) subtitleText.text = sub;

            if (daysSurvivedValue != null) daysSurvivedValue.text = $"{summary.DaysSurvived} Days";
            if (endingCashValue != null) endingCashValue.text = InvestorProTheme.FormatCurrency(summary.AvailableCash);
            if (portfolioValueText != null) portfolioValueText.text = InvestorProTheme.FormatCurrency(summary.PortfolioMarketValue);
            if (loanPaidValue != null) loanPaidValue.text = InvestorProTheme.FormatCurrency(summary.TotalLoanPrincipalRepaidUsd);
            if (finalMoodValue != null)
            {
                finalMoodValue.text = $"{summary.CombinedFamilyMood}%";
                finalMoodValue.color = summary.CombinedFamilyMood >= 50 ? InvestorProTheme.PositiveGreen : InvestorProTheme.NegativeRed;
            }
            if (extraBreakdownText != null)
            {
                extraBreakdownText.text =
                    $"Net Worth: {InvestorProTheme.FormatCurrency(summary.NetWorth)}   |   Dividends: {InvestorProTheme.FormatCurrency(summary.TotalDividendsEarnedUsd)}   |   Bills & EMI Paid: {InvestorProTheme.FormatCurrency(summary.TotalBillsPaidUsd + summary.TotalEmiPaidUsd)}";
            }

            if (continuePlayingButton != null)
            {
                continuePlayingButton.gameObject.SetActive(isDemoDone);
            }
        }
    }
}
