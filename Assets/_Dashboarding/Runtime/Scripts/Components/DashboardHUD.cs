using Netherlands3D.UI.Components;
using Netherlands3D.UI.ExtensionMethods;
using Netherlands3D.UI_Toolkit;
using UnityEngine;
using UnityEngine.UIElements;

namespace Netherlands3D.Dashboarding.UI
{
    [UxmlElement]
    public partial class DashboardHUD : VisualElement
    {
        private readonly VisualElement programOverview;
        private readonly VisualElement phaseProgress;
        private readonly VisualElement phaseChanges;

        public DashboardHUD()
        {
            this.CloneComponentTree("Components");
            this.AddComponentStylesheet("Components");

            var phaseView = this.Q<ToggleSwitch>("DashboardViewSwitch");
            programOverview = this.Q("ProgramOverviewContent");
            phaseProgress = this.Q("PhaseProgressContent");
            phaseChanges = this.Q("PhaseChangesPanel");

            var phaseComparison = phaseChanges.Q<DashboardPhaseComparisonPanel>();
            var housingTypes = this.Q<ToggleButtonGroup>("HousingTypes");
            var nonHousingButton = housingTypes.Q("NonHousingType");
            housingTypes.RegisterValueChangedCallback(evt => ShowHousingType(evt.newValue));
            ShowHousingType(housingTypes.value);

            phaseView.RegisterValueChangedCallback(evt => ShowPhaseView(evt.newValue));
            ShowPhaseView(phaseView.value);

            void ShowHousingType(ToggleButtonGroupState selection)
            {
                for (var i = 0; i < selection.length; i++)
                {
                    if (housingTypes.GetButton(i) != nonHousingButton)
                        continue;

                    phaseComparison.NonHousing = selection[i];
                    return;
                }
            }
        }

        private void ShowPhaseView(bool showPhaseProgress)
        {
            programOverview.EnableInClassList(UtilityClassConstants.HIDDEN, showPhaseProgress);
            phaseProgress.EnableInClassList(UtilityClassConstants.HIDDEN, !showPhaseProgress);
            phaseChanges.EnableInClassList(UtilityClassConstants.HIDDEN, !showPhaseProgress);
            phaseChanges.Q<DashboardPhaseComparisonPanel>().ResetView();
            schedule.Execute(ResetScrollPositions);
        }

        private void ResetScrollPositions()
        {
            foreach (var scrollView in this.Q("Sidebar").Query<UnityEngine.UIElements.ScrollView>().ToList())
                scrollView.scrollOffset = Vector2.zero;
        }
    }
}
