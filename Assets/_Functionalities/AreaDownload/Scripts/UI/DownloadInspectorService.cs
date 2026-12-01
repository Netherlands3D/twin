/*
 *  Copyright (C) X Gemeente
 *                X Amsterdam
 *                X Economic Services Departments
 *
 *  Licensed under the EUPL, Version 1.2 or later (the "License");
 *  You may not use this work except in compliance with the License.
 *  You may obtain a copy of the License at:
 *
 *    https://github.com/Amsterdam/Netherlands3D/blob/main/LICENSE.txt
 *
 *  Unless required by applicable law or agreed to in writing, software
 *  distributed under the License is distributed on an "AS IS" basis,
 *  WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or
 *  implied. See the License for the specific language governing
 *  permissions and limitations under the License.
 */

using System;
using GG.Extensions;
using Netherlands3D.Collada;
using Netherlands3D.Coordinates;
using Netherlands3D.Dxf;
using Netherlands3D.Functionalities.AreaDownload;
using Netherlands3D.Services;
using Netherlands3D.Twin.Layers.LayerTypes.Polygons;
using Netherlands3D.Twin.UI;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Netherlands3D.Twin;
using Netherlands3D.Twin.Cameras;
using Netherlands3D.UI_Toolkit;
using Netherlands3D.UI.Components;
using Netherlands3D.UI.Panels;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UIElements;

namespace Netherlands3D.Functionalities
{
    public class DownloadInspectorService : MonoBehaviour
    {
        [DllImport("__Internal")]
        private static extern void CopyToClipboard(string textToCopy);

        [Header("Settings")]
        [Tooltip("In what coordinate system should the coordinates be shown to the user?")]
        [SerializeField] private CoordinateSystem DisplayCrs = CoordinateSystem.RD;
        
        private Coordinate NorthEast => ConvertBoundsToCoordinates(selectedArea).northEast;
        private Coordinate SouthWest => ConvertBoundsToCoordinates(selectedArea).southWest;

        public string NorthExtent => NorthEast.northing.ToString("0");
        public string SouthExtent => SouthWest.northing.ToString("0");
        public string EastExtent => NorthEast.easting.ToString("0");
        public string WestExtent => SouthWest.easting.ToString("0");
        
        private WorldAnnotation northEastTooltip;
        private WorldAnnotation southWestTooltip;
        private FloatingElement northEastFloatingElement;
        private FloatingElement southWestFloatingElement;
        private const float MaxPixelDistanceOffset = 100;
        private const float worldSpaceOffset = 10;
        private WorldUIService worldUIService;
        private CameraService cameraService;
        private AppRootBehaviour appRootBehaviour;

        public Bounds SelectedArea => selectedArea;

        private Bounds selectedArea;
        private List<Vector3> selectedAreaPoints = new();
        
        public UnityEvent<Bounds> OnSelectionBoundsChanged = new();

        public ExportFormat ExportFormat => selectedExportFormat;

        [SerializeField] private LayerMask includedLayers;
        [SerializeField] private float minClipBoundsHeight = 1000.0f;
        private ExportFormat selectedExportFormat = ExportFormat.Collada;

        private GameObject exporterObject;

        private void Start()
        {
            OnSelectionBoundsChanged.AddListener(WhenSelectionBoundsChanged);
            
            PolygonSelectionService selectionService = ServiceLocator.GetService<PolygonSelectionService>();
            selectionService.OnDeselectActivePolygon.AddListener(WhenDeselected);

            PolygonCreationService creationService = ServiceLocator.GetService<PolygonCreationService>();
            creationService.GridInput.whenDrawingArea.AddListener(SetDuringSelectionAreaBounds);
            creationService.GridInput.whenAreaIsSelected.AddListener(SetSelectionAreaBounds);
            
            worldUIService  = ServiceLocator.GetService<WorldUIService>();
            cameraService = App.Cameras;
            appRootBehaviour = App.UIRoot;
            
            northEastTooltip = CreateCoordinateLabel(ref northEastFloatingElement);
            northEastTooltip.SetSnappingSide(WorldAnnotation.SnappingSide.Right);
            southWestTooltip = CreateCoordinateLabel(ref southWestFloatingElement);
            southWestTooltip.SetSnappingSide(WorldAnnotation.SnappingSide.Left);
            southWestTooltip.EnableInClassList(UtilityClassConstants.HIDDEN, true);
            northEastTooltip.EnableInClassList(UtilityClassConstants.HIDDEN, true);
        }
       
        private void OnDestroy()
        {
            OnSelectionBoundsChanged.RemoveListener(WhenSelectionBoundsChanged);
            
            PolygonSelectionService selectionService = ServiceLocator.GetService<PolygonSelectionService>();
            selectionService.OnDeselectActivePolygon.RemoveListener(WhenDeselected);

            PolygonCreationService creationService = ServiceLocator.GetService<PolygonCreationService>();
            creationService.GridInput.whenDrawingArea.RemoveListener(SetDuringSelectionAreaBounds);
            creationService.GridInput.whenAreaIsSelected.RemoveListener(SetSelectionAreaBounds);

            worldUIService.RemoveFromFloatingElementsContent(northEastFloatingElement);
            northEastFloatingElement = null;
            worldUIService.RemoveFromFloatingElementsContent(southWestFloatingElement);
            southWestFloatingElement = null;
        }
        
        private WorldAnnotation CreateCoordinateLabel(ref FloatingElement floatingElement)
        {
            floatingElement = new FloatingElement();
            worldUIService.AddToFloatingElementsContent(floatingElement);
            WorldAnnotation annotation = new WorldAnnotation("");
            annotation.IsCoordinate = true;
            floatingElement.Add(annotation);
            return annotation;
        }
        
        void Update()
        {
            if (selectedArea.size == Vector3.zero || northEastFloatingElement == null || southWestFloatingElement == null) return;
            
            Vector3 ne = NorthEast.ToUnity();
            Vector3 sw = SouthWest.ToUnity();
            Vector3 diagonal = (ne - sw).normalized;
            
            Vector3 camRight = cameraService.ActiveCamera.transform.right;
            camRight.y = 0f;
            if (camRight.sqrMagnitude < 0.001f) return;

            camRight.Normalize();
            float northDot = Vector3.Dot(camRight, diagonal);
            bool lookingNorth = northDot > 0f;
            UpdateCoordinateTooltip(NorthEast, ref northEastFloatingElement, ref northEastTooltip);
            UpdateCoordinateTooltip(SouthWest, ref southWestFloatingElement, ref southWestTooltip);
            northEastTooltip.SetSnappingSide(lookingNorth ? WorldAnnotation.SnappingSide.Right : WorldAnnotation.SnappingSide.Left);
            southWestTooltip.SetSnappingSide(lookingNorth ? WorldAnnotation.SnappingSide.Left : WorldAnnotation.SnappingSide.Right);
        }

        private void UpdateCoordinateTooltip(Coordinate coordinate, ref FloatingElement element, ref WorldAnnotation label)
        {
            var screenPos =  cameraService.ActiveCamera.WorldToScreenPoint(coordinate.ToUnity());
            Vector2 panelPos = appRootBehaviour.GetUIPositionFromScreenPosition(screenPos);
            var localPos = worldUIService.FloatingElementsContent.WorldToLocal(panelPos);
            element.SetPosition(localPos);

            var offsetScreenPos = cameraService.ActiveCamera.WorldToScreenPoint(coordinate.ToUnity() + cameraService.ActiveCamera.transform.right * worldSpaceOffset);
            float dist = Mathf.Abs(offsetScreenPos.x - screenPos.x);
            float pixelOffset = Mathf.Min(dist, MaxPixelDistanceOffset);
            label.SetLabelOffset(pixelOffset);
        }

        public void SetNorthValue(int value)
        {
            Coordinate newCoord = new Coordinate(DisplayCrs, NorthEast.easting, value);
            Vector3 pos = newCoord.ToUnity();
            Vector3 newMax = new Vector3(selectedArea.max.x, selectedArea.max.y, pos.z);
            selectedArea.SetMinMax(selectedArea.min, newMax);
            ApplyBounds();
        }

        public void SetSouthValue(int value)
        {
            Coordinate newCoord = new Coordinate(DisplayCrs, NorthEast.easting, value);
            Vector3 pos = newCoord.ToUnity();
            Vector3 newMin = new Vector3(selectedArea.min.x, selectedArea.min.y, pos.z);
            selectedArea.SetMinMax(newMin, selectedArea.max);
            ApplyBounds();
        }

        public void SetEastValue(int value)
        {
            Coordinate newCoord = new Coordinate(DisplayCrs, value, NorthEast.northing);
            Vector3 pos = newCoord.ToUnity();
            Vector3 newMax = new Vector3(pos.x, selectedArea.max.y, selectedArea.max.z);
            selectedArea.SetMinMax(selectedArea.min, newMax);
            ApplyBounds();
        }

        public void SetWestValue(int value)
        {
            Coordinate newCoord = new Coordinate(DisplayCrs, value, NorthEast.northing); 
            Vector3 pos = newCoord.ToUnity();
            Vector3 newMin = new Vector3(pos.x, selectedArea.min.y, selectedArea.min.z);
            selectedArea.SetMinMax(newMin, selectedArea.max);
            ApplyBounds();
        }

        private void ApplyBounds()
        {
            SetSelectionAreaBounds(selectedArea);
            PolygonCreationService creationService = ServiceLocator.GetService<PolygonCreationService>();
            selectedAreaPoints.Clear();
            selectedAreaPoints.Add(new Vector3(selectedArea.min.x, selectedArea.center.y, selectedArea.max.z));
            selectedAreaPoints.Add(new Vector3(selectedArea.max.x, selectedArea.center.y, selectedArea.max.z));
            selectedAreaPoints.Add(new Vector3(selectedArea.max.x, selectedArea.center.y, selectedArea.min.z));
            selectedAreaPoints.Add(new Vector3(selectedArea.min.x, selectedArea.center.y, selectedArea.min.z));
            creationService.UpdateGridSelectionFromPoints(selectedAreaPoints);
        }

        private void WhenSelectionBoundsChanged(Bounds selectedArea)
        {
            this.selectedArea = selectedArea;
            southWestTooltip.EnableInClassList(UtilityClassConstants.HIDDEN, false);
            northEastTooltip.EnableInClassList(UtilityClassConstants.HIDDEN, false);
            southWestTooltip.SetText($"X: {WestExtent}\nY: {SouthExtent}".Trim());
            northEastTooltip.SetText($"X: {EastExtent}\nY: {NorthExtent}".Trim());
        }

        public void SetDuringSelectionAreaBounds(Bounds selectedAreaBounds)
        {
            OnSelectionBoundsChanged.Invoke(selectedAreaBounds);
        }

        private void WhenDeselected()
        {
            southWestTooltip.EnableInClassList(UtilityClassConstants.HIDDEN, true);
            northEastTooltip.EnableInClassList(UtilityClassConstants.HIDDEN, true);

            ClearSelection();
        }
        public void SetSelectionAreaBounds(Bounds selectedAreaBounds)
        {
            this.selectedArea = selectedAreaBounds;
            OnSelectionBoundsChanged.Invoke(this.selectedArea);
        }

        // TODO: This should be moved to the Coordinates package and make it configurable whether you want a 2D (where
        // the y equals the center of the bound) or a 3D results (containing the full bounds)
        private (Coordinate southWest, Coordinate northEast) ConvertBoundsToCoordinates(Bounds bounds)
        {
            var minUnityPosition = new Vector3(bounds.min.x, bounds.center.y, bounds.min.z);
            var min = new Coordinate(minUnityPosition);
            var southWest = min.Convert(DisplayCrs);

            var maxUnityPosition = new Vector3(bounds.max.x, bounds.center.y, bounds.max.z);
            var max = new Coordinate(maxUnityPosition);
            var northEast = max.Convert(DisplayCrs);

            return (southWest, northEast);
        }
        
        public void CopySouthWestToClipboard()
        {
            var text = $"{WestExtent},{SouthExtent}";
#if UNITY_WEBGL && !UNITY_EDITOR
            CopyToClipboard(text);
#else
            GUIUtility.systemCopyBuffer = text;
#endif
        }

        public void CopyNorthEastToClipboard()
        {
            var text = $"{EastExtent},{NorthExtent}";
#if UNITY_WEBGL && !UNITY_EDITOR
            CopyToClipboard(text);
#else
            GUIUtility.systemCopyBuffer = text;
#endif
        }

        public void Download()
        {
            if (!Netherlands3D.Twin.Projects.ProjectExportAccess.IsAllowed)
                return;

            ModelFormatCreation exportScript = selectedExportFormat switch
            {
                ExportFormat.Collada => GetOrAdd<ColladaCreation>(),
                ExportFormat.AutodeskDXF => GetOrAdd<DXFCreation>(),
                _ => null
            };

            if (exportScript == null)
                return;

            Debug.Log($"Exporting {selectedExportFormat} of area bounds: {selectedArea}");

            exportScript.StartDownload(includedLayers, selectedArea, minClipBoundsHeight);
        }

        private T GetOrAdd<T>() where T : ModelFormatCreation
        {
            //the exporter will destroy the exporterObject on finish exporting
            if (exporterObject == null)
                exporterObject = new GameObject("Exporter");

                var comp = exporterObject.GetComponent<T>();
            return comp != null ? comp : exporterObject.AddComponent<T>();
        }

        public void SetExportFormat(ExportFormat format)
        {
            selectedExportFormat = format;
        }

        public void ClearSelection()
        {
            selectedArea = new Bounds()
            {
                center = Vector3.zero,
                size = Vector3.zero
            };
            selectedAreaPoints.Clear();
        }
    }
}
