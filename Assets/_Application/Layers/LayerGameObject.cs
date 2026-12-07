using System;
using System.Collections.Generic;
using Netherlands3D.Coordinates;
using Netherlands3D.LayerStyles;
using Netherlands3D.Twin.Cameras;
using Netherlands3D.Twin.Layers.Properties;
using Netherlands3D.Twin.Utility;
using UnityEngine;
using UnityEngine.Events;
using Netherlands3D.Twin.Samplers;
using Netherlands3D.Services;
using System.Linq;
using Netherlands3D.Twin.Layers.ExtensionMethods;

#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Netherlands3D.Twin.Layers
{
    public enum SpawnLocation
    {
        Auto = -1, // Do not pass a spawn location - similar to Instantiate without position and rotation properties
        OpticalCenter = 0, //Center of the screen calculated through the optical Raycaster, keep the prefab rotation
        CameraPosition = 1, //Position and rotation of the main camera
        PrefabPosition = 2 //keep the original prefab position and rotation
    }

    public abstract class LayerGameObject : MonoBehaviour
    {
        [SerializeField] private string prefabIdentifier;
        [SerializeField] private SpriteState thumbnail;
        [SerializeField] private SpawnLocation spawnLocation;
        public string PrefabIdentifier => prefabIdentifier;
        public SpriteState Thumbnail => thumbnail;
        public SpawnLocation SpawnLocation { get => spawnLocation; set => spawnLocation = value; }
        
        public UnityEvent<string> VisualisationError = new();
        
        public string Name
        {
            get => LayerData.Name;
            set => LayerData.Name = value;
        }

        public bool HasLayerData => LayerData != null;

        private LayerData layerData;
        public LayerData LayerData => layerData;
        public abstract BoundingBox Bounds { get; }
        
        public Dictionary<object, StylingFeature> StylingFeatures { get; private set; } = new();
        public Func<StylingFeature, StylingFeature> OnStylingFeatureCreated;
        private readonly List<Func<StylingFeature, StylingPropertyData>> runtimeStyleSources = new();
        public event Action StylingChanged;
        
        public StylingFeature GetStylingFeatureByGeometry(object geometry)
        {
            StylingFeatures.TryGetValue(geometry, out var feature);
            return feature;
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            if(Application.isPlaying)
                return;
         
            if (string.IsNullOrEmpty(prefabIdentifier) || prefabIdentifier == "00000000000000000000000000000000")
            {
                var pathToPrefab = AssetDatabase.GetAssetPath(this);
                if (!string.IsNullOrEmpty(pathToPrefab))
                {
                    var metaID = AssetDatabase.GUIDFromAssetPath(pathToPrefab);
                    prefabIdentifier = metaID.ToString();
                    EditorUtility.SetDirty(this);
                }
            }
        }

#endif

        [Obsolete("Do not use Awake in subclasses, use OnLayerInitialize instead", true)]
        private void Awake()
        {
        }

        public void SetData(LayerData layerData)
        {
            if (this.LayerData == layerData) return;

            //remove the old listeners from previous layerdata
            if (this.layerData != null)
                UnregisterEventListeners();

            //todo: what if layerData is null? e.g. because it was destroyed before the visualisation was loaded
            this.layerData = layerData;

            OnVisualizationInitialize();
            // Call a template method that children are free to play with - this way we can avoid using
            // the start method directly and prevent forgetting to call the base.Start() from children
            LoadPropertiesInVisualisations();
            RegisterEventListeners();
            OnLayerActiveInHierarchyChanged(LayerData.ActiveInHierarchy); //initialize the visualizations with the correct visibility

            //todo move this into loadproperties?
            ApplyStyling();

            OnVisualizationReady();
            RemoveOldStylingData();
        }

        protected virtual void RegisterEventListeners()
        {
            layerData.ParentChanged.AddListener(OnLayerDataParentChanged);
            layerData.ChildrenChanged.AddListener(OnProxyTransformChildrenChanged);
            layerData.ParentOrSiblingIndexChanged.AddListener(OnSiblingIndexOrParentChanged);
            layerData.LayerActiveInHierarchyChanged.AddListener(OnLayerActiveInHierarchyChanged);
            layerData.LayerDoubleClicked.AddListener(OnDoubleClick);
            layerData.OnPrefabIdChanged.AddListener(DestroyLayerGameObject);
            layerData.LayerSelected.AddListener(OnSelect);
            layerData.LayerDeselected.AddListener(OnDeselect);
            layerData.LayerDestroyed.AddListener(DestroyLayerGameObject);

            var styles = LayerData.GetProperties<StylingPropertyData>();
            foreach (var style in styles)
                style.OnStylingChanged.AddListener(ApplyStyling);
        }

        protected virtual void UnregisterEventListeners()
        {
            layerData.ParentChanged.RemoveListener(OnLayerDataParentChanged);
            layerData.ChildrenChanged.RemoveListener(OnProxyTransformChildrenChanged);
            layerData.ParentOrSiblingIndexChanged.RemoveListener(OnSiblingIndexOrParentChanged);
            layerData.LayerActiveInHierarchyChanged.RemoveListener(OnLayerActiveInHierarchyChanged);
            layerData.LayerDoubleClicked.RemoveListener(OnDoubleClick);
            layerData.OnPrefabIdChanged.RemoveListener(DestroyLayerGameObject);
            layerData.LayerSelected.RemoveListener(OnSelect);
            layerData.LayerDeselected.RemoveListener(OnDeselect);
            layerData.LayerDestroyed.RemoveListener(DestroyLayerGameObject);

            var styles = LayerData.GetProperties<StylingPropertyData>();
            foreach (var style in styles)
                style.OnStylingChanged.RemoveListener(ApplyStyling);
        }

        /// <summary>
        /// Called when the Layer needs to be (re)initialised once a new LayerData is provided.
        ///
        /// As soon as a LayerData property is assigned to this LayerGameObject, this method is called to initialize
        /// this layer game object. Keep in mind that this could be called from the Awake function, it is recommended
        /// to use this as little as possible.
        ///
        /// When using the LayerSpawner, the OnLayerReady will be called once after this method is fired the first time.
        /// When you have a custom instantiation flow this is not guaranteed.
        /// </summary>
        protected virtual void OnVisualizationInitialize()
        {
            // Intentionally left blank as it is a template method and child classes should not have to
            // call `base.OnLayerInitialize` (and possibly forget to do that)
        }

        [Obsolete("Do not use Start in subclasses, use OnLayerReady instead", true)]
        private void Start()
        {
        }

        protected virtual void OnVisualizationReady()
        {
            // Intentionally left blank as it is a template method and child classes should not have to
            // call `base.OnLayerReady` (and possibly forget to do that)
        }

        private void LoadPropertiesInVisualisations()
        {
            foreach (var visualisation in GetComponents<IVisualizationWithPropertyData>())
            {
                visualisation.LoadProperties(LayerData.LayerProperties);
            }
        }

        protected virtual void OnEnable()
        {
           
        }

        protected virtual void OnDisable()
        {
           
        }

        public virtual void OnSelect(LayerData layer)
        {
        }

        public virtual void OnDeselect(LayerData layer)
        {
        }

        public virtual void DestroyLayer() //todo: remove this function?
        {
            App.Layers.Remove(LayerData);
        }

        public virtual void DestroyLayerGameObject()
        {
            //don't unsubscribe in OnDisable, because we still want to be able to center to a LayerGameObject
            UnregisterEventListeners();
            runtimeStyleSources.Clear();
            StylingChanged = null;
            Destroy(gameObject);
        }

        public virtual void OnProxyTransformChildrenChanged()
        {
            //called when the Proxy's children change            
        }

        public virtual void OnLayerDataParentChanged()
        {
            //called when the Proxy's parent changes            
        }

        public virtual void OnSiblingIndexOrParentChanged()
        {
            //called when the Proxy's sibling index changes. Also called when the parent changes but the sibling index stays the same.            
        }

        public virtual void OnLayerActiveInHierarchyChanged(bool isActive)
        {
            //called when the Proxy's active state changes.          
        }

        protected virtual void OnDoubleClick(LayerData layer)
        {
            CenterInView();
        }

        public void CenterInView()
        {
            if (Bounds == null)
            {
                Debug.LogError("Bounds object is null, no bounds specified to center to.");
                return;
            }

            Coordinate targetCoordinate = Bounds.Center;
            if (targetCoordinate.PointsLength == 2) //2D CRS, use the heigtmap to estimate the height.
            {
                targetCoordinate = targetCoordinate.Convert(CoordinateSystems.connectedCoordinateSystem);
                float height = ServiceLocator.GetService<HeightMap>().GetHeight(targetCoordinate);
                targetCoordinate.height = height;
            }

            var convertedBounds = new BoundingBox(Bounds.BottomLeft, Bounds.TopRight);
            convertedBounds.Convert(CoordinateSystems.connectedCoordinateSystem); //convert the bounds so to the connected 
            var targetDistance = convertedBounds.GetSizeMagnitude();

            // !IMPORTANT: we deselect the layer, because if we don't do this, the TransformHandles might be connected to this LayerGameObject
            // This causes conflicts between the transformHandles and the Origin Shifter system, because the Transform handles will try to move the gameObject to the old (pre-shift) position.
            LayerData.DeselectLayer();
            //move the camera to the center of the bounds, and move it back by the size of the bounds (2x the extents)
            Camera.main.GetComponent<MoveCameraToCoordinate>().LookAtTarget(targetCoordinate, targetDistance); //sizeMagnitude returns 2x the extents
        }

        public void SendErrorMessage(string errorMessage)
        {
            VisualisationError.Invoke(errorMessage);
        }
        
        #region Styling

        public Symbolizer GetStyling(StylingFeature feature)
        {
            var stylingPropertyDatas = LayerData.GetProperties<StylingPropertyData>();
            if (runtimeStyleSources.Count > 0)
                stylingPropertyDatas = GetRuntimeStyles(feature).Concat(stylingPropertyDatas);

            if (stylingPropertyDatas == null || !stylingPropertyDatas.Any()) return null;

            return StyleResolver.Instance.GetStyling(feature, stylingPropertyDatas);
        }

        public void RegisterRuntimeStyleSource(Func<StylingFeature, StylingPropertyData> source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (runtimeStyleSources.Contains(source)) return;

            runtimeStyleSources.Add(source);
            if (HasLayerData && !LayerData.IsDisposed)
                ApplyStyling();
        }

        public void UnregisterRuntimeStyleSource(Func<StylingFeature, StylingPropertyData> source)
        {
            if (!runtimeStyleSources.Remove(source)) return;

            if (HasLayerData && !LayerData.IsDisposed)
                ApplyStyling();
        }

        private IEnumerable<StylingPropertyData> GetRuntimeStyles(StylingFeature feature)
        {
            // Saved styles are resolved afterwards, so user styling takes precedence.
            foreach (var source in runtimeStyleSources)
            {
                var style = source(feature);
                if (style != null)
                    yield return style;
            }
        }

        public virtual void ApplyStyling()
        {
            StylingChanged?.Invoke();
        }
        
        public virtual void ApplyStylingToFeature(StylingFeature feature)
        {
            //called when the Styling of a single feature of the visualization changes
        }

        #endregion

        #region Features

        /// <summary>
        /// Creates a list of features for each component of type T on this game object. This list is not automatically
        /// recorded in the local list of features to allow streaming services to request a list per tile, or to perform
        /// actions or filtering before registering these features.
        /// </summary>
        protected List<StylingFeature> CreateFeaturesByType<T>() where T : Component
        {
            return CreateFeaturesByType<T>(this.gameObject);
        }
        
        protected List<StylingFeature> CreateFeaturesByType<T>(GameObject target) where T : Component
        {
            var cachedFeatures = new List<StylingFeature>();

            // By default, consider each Unity.Component of type T as a "Feature" and create an ExpressionContext to
            // select the correct styling Rule to apply to the given "Feature". 
            var components = target.GetComponentsInChildren<T>();

            foreach (var component in components)
            {
                cachedFeatures.Add(CreateFeature(component));
            }

            return cachedFeatures;
        }

        /// <summary>
        /// Create a Feature object from the given Component, this method is meant as an extension point
        /// for LayerGameObjects to add more information to the Attribute (ExpressionContext) of the given Feature.
        ///
        /// For example: to be able to match on material names you need to include the material names in the attributes.
        /// </summary>
        public StylingFeature CreateFeature(object geometry)
        {
            StylingFeature feature = StylingFeature.Create(this, geometry);
            AddAttributesToLayerFeature(feature);
            if(OnStylingFeatureCreated != null)
                feature = OnStylingFeatureCreated.Invoke(feature);
            return feature;
        }

        /// <summary>
        /// Construct attributes onto the layer feature so that the styling system can
        /// use that as input to pick the correct style.
        ///
        /// This could result in, what seems, duplication if a layer has a native type that also produces a series of
        /// properties; however, this mechanism will ensure that all layers are treated equally for the styling system
        /// and that the properties are encoded as Expression types so that the expression system does not need to do
        /// ad hoc implicit conversions from a primitive to an Expression type. 
        /// </summary>
        protected virtual StylingFeature AddAttributesToLayerFeature(StylingFeature feature)
        {
            return feature;
        }

        #endregion

        protected T GetAndCacheComponent<T>(ref T cache) where T : class
        {
            // 'is' works both on interfaces and Unity's lifecycle check because is is overridden
            if (cache is null)
            {
                cache = GetComponent<T>();
            }

            return cache;
        }

        public void InitProperty<T>(List<LayerPropertyData> properties, Action<T> onInit = null, params object[] constructorArgs)
            where T : LayerPropertyData
        {
            T property = properties.OfType<T>().FirstOrDefault();
            if (property != null)
                return;
            
            property = (T)Activator.CreateInstance(typeof(T), constructorArgs);
            LayerData.SetProperty(property);
            
            onInit?.Invoke(property);
        }

        #region BackwardsCompatibility

        

        
        private List<StylingPropertyData> oldStylingData = new();
        public void ConvertOldStylingDataIntoProperty(List<LayerPropertyData> properties, string propertyName, StylingPropertyData targetStylingPropertyData)
        {
            //BC conversion, finding all stylkingpropertydatas without any correct type and storing data in the correct places
            //and if needed clear the properties from old data
            var styles = properties.GetAll<StylingPropertyData>().ToList();
            Dictionary<string, StylingRule> rulesToCopy = new();

            foreach (var style in styles)
            {
                //must not be subclass of StylingPropertyData and be this exact type
                if (style.GetType() != typeof(StylingPropertyData))
                    continue;
               
                if (!style.StylingRules.Keys.Any(k => k.Contains(propertyName)))
                    continue;

                foreach (var kvp in style.StylingRules)
                {
                    rulesToCopy[kvp.Key] = kvp.Value;
                }
                
                oldStylingData.Add(style);
            }
            
            foreach (var kvp in rulesToCopy)
            {
                targetStylingPropertyData.StylingRules[kvp.Key] = kvp.Value;
            }
        }

        private void RemoveOldStylingData()
        {
            if(oldStylingData.Count == 0) return;
            foreach (var style in oldStylingData)
                LayerData.RemoveProperty(style);
        }
        
        #endregion
    }
}
