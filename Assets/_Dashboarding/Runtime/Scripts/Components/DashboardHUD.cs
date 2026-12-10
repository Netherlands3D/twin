using Netherlands3D.UI.Components;
using Netherlands3D.UI.ExtensionMethods;
using Netherlands3D.UI_Toolkit;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UIElements;

namespace Netherlands3D.Dashboarding.UI
{
    [UxmlElement]
    public partial class DashboardHUD : VisualElement
    {
        private readonly VisualElement programOverview;
        private readonly VisualElement phaseProgress;
        private readonly VisualElement phaseChanges;
        private readonly ToggleSwitch phaseView;
        private readonly ToggleButtonGroup planPhases;
        private readonly ToggleButtonGroup housingTypes;
        private bool hasProgramData = true;

        internal UnityEvent SelectionChanged { get; } = new();
        internal bool IsPhaseView => phaseView.value;
        internal bool NonHousing => housingTypes.value.length > 1 && housingTypes.value[1];

        internal string SelectedProgramPhase
        {
            get
            {
                if (IsPhaseView)
                    return null;

                var selection = planPhases.value;
                for (var i = 1; i < selection.length; i++)
                {
                    if (selection[i])
                        return planPhases.GetButton(i).name;
                }

                return null;
            }
        }

        public DashboardHUD()
        {
            this.CloneComponentTree("Components");
            this.AddComponentStylesheet("Components");

            phaseView = this.Q<ToggleSwitch>("DashboardViewSwitch");
            planPhases = this.Q<ToggleButtonGroup>("PlanPhases");
            programOverview = this.Q("ProgramOverviewContent");
            phaseProgress = this.Q("PhaseProgressContent");
            phaseChanges = this.Q("PhaseChangesPanel");

            var phaseComparison = phaseChanges.Q<DashboardPhaseComparisonPanel>();
            housingTypes = this.Q<ToggleButtonGroup>("HousingTypes");
            housingTypes.RegisterValueChangedCallback(_ => ShowHousingType());
            ShowHousingType();
            planPhases.RegisterValueChangedCallback(_ => SelectionChanged.Invoke());

            phaseView.RegisterValueChangedCallback(evt => ShowPhaseView(evt.newValue));
            ShowPhaseView(phaseView.value);

            void ShowHousingType()
            {
                this.Q("HousingProgramCharts").EnableInClassList(UtilityClassConstants.HIDDEN, NonHousing);
                this.Q("NonHousingProgramCharts").EnableInClassList(UtilityClassConstants.HIDDEN, !NonHousing);
                this.Q("HousingPhaseCharts").EnableInClassList(UtilityClassConstants.HIDDEN, NonHousing);
                this.Q("NonHousingPhaseCharts").EnableInClassList(UtilityClassConstants.HIDDEN, !NonHousing);
                phaseComparison.NonHousing = NonHousing;
                SelectionChanged.Invoke();
                schedule.Execute(ResetScrollPositions);
            }
        }

        private void ShowPhaseView(bool showPhaseProgress)
        {
            SetProgramDataAvailable(hasProgramData);
            phaseProgress.EnableInClassList(UtilityClassConstants.HIDDEN, !showPhaseProgress);
            phaseChanges.EnableInClassList(UtilityClassConstants.HIDDEN, !showPhaseProgress);
            planPhases.EnableInClassList(UtilityClassConstants.HIDDEN, showPhaseProgress);
            phaseChanges.Q<DashboardPhaseComparisonPanel>().ResetView();
            SelectionChanged.Invoke();
            schedule.Execute(ResetScrollPositions);
        }

        internal void SetDataAvailable(bool available) => planPhases.SetEnabled(available);

        internal void SetProgramDataAvailable(bool available)
        {
            hasProgramData = available;
            programOverview.EnableInClassList(UtilityClassConstants.HIDDEN, IsPhaseView || !available);
            this.Q("EmptyProgramSelection").EnableInClassList(UtilityClassConstants.HIDDEN, IsPhaseView || available);
        }

        private void ResetScrollPositions()
        {
            foreach (var scrollView in this.Q("Sidebar").Query<UnityEngine.UIElements.ScrollView>().ToList())
                scrollView.scrollOffset = Vector2.zero;
        }
    }
}
