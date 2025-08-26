using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.Revit.DB;
using AsBuilt.Models;

namespace AsBuilt.Services
{
    public class MaterialService
    {
        private readonly Document _doc;
        private Dictionary<string, WallType> _wallTypes;
        private Dictionary<string, Material> _materials;

        public MaterialService(Document doc)
        {
            _doc = doc;
            _wallTypes = new Dictionary<string, WallType>();
            _materials = new Dictionary<string, Material>();
            LoadExistingMaterials();
        }

        private void LoadExistingMaterials()
        {
            var materials = new FilteredElementCollector(_doc)
                .OfClass(typeof(Material))
                .Cast<Material>();

            foreach (var material in materials)
            {
                _materials[material.Name] = material;
            }
        }

        public void SetupMaterials(Dictionary<string, MaterialDefinition> materialDefinitions)
        {
            // Get base wall type
            WallType baseWallType = new FilteredElementCollector(_doc)
                .OfClass(typeof(WallType))
                .Cast<WallType>()
                .FirstOrDefault(wt => wt.Name.Contains("Generic") || wt.Kind == WallKind.Basic);

            if (baseWallType == null)
            {
                throw new InvalidOperationException("No base wall type found");
            }

            foreach (var kvp in materialDefinitions)
            {
                string materialKey = kvp.Key;
                MaterialDefinition definition = kvp.Value;

                try
                {
                    WallType newWallType = CreateWallType(baseWallType, materialKey, definition);
                    _wallTypes[materialKey] = newWallType;
                }
                catch (Exception ex)
                {
                    TaskDialog.Show("Material Setup Error", 
                        $"Failed to create wall type '{materialKey}': {ex.Message}");
                }
            }
        }

        private WallType CreateWallType(WallType baseType, string name, MaterialDefinition definition)
        {
            // Duplicate the base wall type
            WallType newWallType = baseType.Duplicate(name) as WallType;
            
            // Create compound structure
            CompoundStructure structure = newWallType.GetCompoundStructure();
            
            // Clear existing layers
            while (structure.LayerCount > 0)
            {
                structure.DeleteLayer(0);
            }

            // Add new layers
            IList<CompoundStructureLayer> layers = new List<CompoundStructureLayer>();
            
            foreach (var layerDef in definition.Layers)
            {
                Material material = GetOrCreateMaterial(layerDef.Material);
                MaterialFunctionAssignment function = DetermineMaterialFunction(layerDef.Material);
                
                double thickness = layerDef.Thickness / 12.0; // Convert inches to feet
                CompoundStructureLayer layer = new CompoundStructureLayer(thickness, function, material.Id);
                layers.Add(layer);
            }

            structure.SetLayers(layers);

            // Set shell layers
            if (definition.Layers.Count >= 3)
            {
                structure.SetNumberOfShellLayers(ShellLayerType.Exterior, 1);
                structure.SetNumberOfShellLayers(ShellLayerType.Interior, 1);
            }

            newWallType.SetCompoundStructure(structure);
            
            return newWallType;
        }

        private Material GetOrCreateMaterial(string materialName)
        {
            // Try to find existing material
            if (_materials.ContainsKey(materialName))
            {
                return _materials[materialName];
            }

            // Look for similar material
            var similarMaterial = _materials.Values.FirstOrDefault(m => 
                m.Name.Contains(materialName.Split(',')[0]) || 
                materialName.Contains(m.Name.Split(',')[0]));

            if (similarMaterial != null)
            {
                return similarMaterial;
            }

            // Use default material
            return _materials.Values.FirstOrDefault() ?? 
                   throw new InvalidOperationException("No materials found in project");
        }

        private MaterialFunctionAssignment DetermineMaterialFunction(string materialName)
        {
            if (materialName.Contains("Concrete") || materialName.Contains("Lumber"))
                return MaterialFunctionAssignment.Structure;
            if (materialName.Contains("Insulation"))
                return MaterialFunctionAssignment.Insulation;
            if (materialName.Contains("Gypsum") || materialName.Contains("Board"))
                return MaterialFunctionAssignment.Finish1;
            if (materialName.Contains("Siding"))
                return MaterialFunctionAssignment.Finish2;
            
            return MaterialFunctionAssignment.Finish1;
        }

        public WallType GetWallType(string materialKey)
        {
            if (_wallTypes.ContainsKey(materialKey))
            {
                return _wallTypes[materialKey];
            }

            // Return a default wall type if not found
            return new FilteredElementCollector(_doc)
                .OfClass(typeof(WallType))
                .Cast<WallType>()
                .FirstOrDefault();
        }
    }
}