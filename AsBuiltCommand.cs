using System;
using System.IO;
using System.Linq;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Newtonsoft.Json;
using AsBuilt.Models;
using AsBuilt.Services;

namespace AsBuilt
{
    [Transaction(TransactionMode.Manual)]
    [Regeneration(RegenerationOption.Manual)]
    public class AsBuiltCommand : IExternalCommand
    {
        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
        {
            try
            {
                UIApplication uiapp = commandData.Application;
                Document doc = uiapp.ActiveUIDocument.Document;

                // Load measurements from JSON
                string assemblyPath = System.Reflection.Assembly.GetExecutingAssembly().Location;
                string jsonPath = Path.Combine(Path.GetDirectoryName(assemblyPath), "measurements.json");
                
                if (!File.Exists(jsonPath))
                {
                    TaskDialog.Show("Error", $"Measurements file not found: {jsonPath}");
                    return Result.Failed;
                }

                string jsonContent = File.ReadAllText(jsonPath);
                BuildingData buildingData = JsonConvert.DeserializeObject<BuildingData>(jsonContent);

                // Initialize services
                var materialService = new MaterialService(doc);
                var levelBuilder = new LevelBuilder(doc);
                var wallBuilder = new WallBuilder(doc, materialService);
                var openingBuilder = new OpeningBuilder(doc);
                var dimensionValidator = new DimensionValidator(doc);

                // Setup units
                using (Transaction trans = new Transaction(doc, "Setup Units"))
                {
                    trans.Start();
                    Units units = doc.GetUnits();
                    FormatOptions formatOptions = new FormatOptions();
                    formatOptions.UseDefault = false;
                    formatOptions.SetUnitTypeId(UnitTypeId.FractionalInches);
                    units.SetFormatOptions(SpecTypeId.Length, formatOptions);
                    doc.SetUnits(units);
                    trans.Commit();
                }

                // Create materials
                using (Transaction trans = new Transaction(doc, "Setup Materials"))
                {
                    trans.Start();
                    materialService.SetupMaterials(buildingData.Materials);
                    trans.Commit();
                }

                // Setup dimension types for validation
                using (Transaction trans = new Transaction(doc, "Setup Dimension Types"))
                {
                    trans.Start();
                    dimensionValidator.SetupDimensionTypes();
                    trans.Commit();
                }

                // Create levels
                using (Transaction trans = new Transaction(doc, "Create Levels"))
                {
                    trans.Start();
                    levelBuilder.CreateLevels(buildingData.Levels);
                    trans.Commit();
                }

                // Create walls for each level
                foreach (var levelData in buildingData.Levels)
                {
                    Level revitLevel = levelBuilder.GetLevelByName(levelData.Name);
                    if (revitLevel == null)
                    {
                        TaskDialog.Show("Warning", $"Level '{levelData.Name}' not found");
                        continue;
                    }

                    using (Transaction trans = new Transaction(doc, $"Create Walls - {levelData.Name}"))
                    {
                        trans.Start();

                        foreach (var wallData in levelData.Walls)
                        {
                            try
                            {
                                Wall wall = wallBuilder.CreateWall(wallData, revitLevel, levelData.FloorToFloor);
                                
                                // Add openings
                                if (wall != null && wallData.Openings != null && wallData.Openings.Count > 0)
                                {
                                    openingBuilder.AddOpenings(wall, wallData.Openings);
                                }
                            }
                            catch (Exception ex)
                            {
                                TaskDialog.Show("Wall Creation Error", 
                                    $"Failed to create wall {wallData.Id}: {ex.Message}");
                            }
                        }

                        trans.Commit();
                    }
                }

                // Create floor plans for visualization
                Dictionary<string, ViewPlan> levelViews = new Dictionary<string, ViewPlan>();
                using (Transaction trans = new Transaction(doc, "Create Views"))
                {
                    trans.Start();
                    
                    ViewFamilyType viewFamilyType = new FilteredElementCollector(doc)
                        .OfClass(typeof(ViewFamilyType))
                        .Cast<ViewFamilyType>()
                        .FirstOrDefault(vft => vft.ViewFamily == ViewFamily.FloorPlan);

                    foreach (var levelData in buildingData.Levels)
                    {
                        Level level = levelBuilder.GetLevelByName(levelData.Name);
                        if (level != null)
                        {
                            ViewPlan view = ViewPlan.Create(doc, viewFamilyType.Id, level.Id);
                            levelViews[levelData.Name] = view;
                        }
                    }
                    
                    trans.Commit();
                }

                // Add dimension validations
                if (buildingData.DimensionValidations != null)
                {
                    int totalDimensions = 0;
                    int validatedCount = 0;
                    int deviationCount = 0;

                    foreach (var validationSet in buildingData.DimensionValidations)
                    {
                        if (!levelViews.ContainsKey(validationSet.Level))
                        {
                            TaskDialog.Show("Warning", $"No view found for level '{validationSet.Level}'");
                            continue;
                        }

                        ViewPlan view = levelViews[validationSet.Level];
                        Level level = levelBuilder.GetLevelByName(validationSet.Level);

                        using (Transaction trans = new Transaction(doc, $"Add Dimensions - {validationSet.Level}"))
                        {
                            trans.Start();

                            foreach (var dimData in validationSet.Dimensions)
                            {
                                try
                                {
                                    totalDimensions++;

                                    // Create points from data
                                    XYZ point = new XYZ(dimData.Point[0], dimData.Point[1], level.Elevation);
                                    XYZ direction = new XYZ(dimData.Direction[0], dimData.Direction[1], dimData.Direction[2]).Normalize();
                                    
                                    // Apply offset if provided
                                    if (dimData.Offset != null && dimData.Offset.Length == 3)
                                    {
                                        XYZ offset = new XYZ(dimData.Offset[0], dimData.Offset[1], dimData.Offset[2]);
                                        point = point.Add(offset);
                                    }

                                    // Create second point for dimension
                                    XYZ point2 = point;
                                    
                                    // Create validated dimension
                                    var dim = dimensionValidator.CreateValidatedDimension(
                                        view, 
                                        point, 
                                        point2, 
                                        direction,
                                        dimData.Expected,
                                        dimData.Description);

                                    if (dim != null)
                                    {
                                        validatedCount++;
                                        
                                        // Check if there was a deviation
                                        if (dimData.Expected.HasValue)
                                        {
                                            double actual = dim.Value.HasValue ? dim.Value.Value : 0;
                                            double deviation = Math.Abs(actual - dimData.Expected.Value);
                                            if (deviation > dimData.Tolerance)
                                            {
                                                deviationCount++;
                                            }
                                        }
                                    }
                                }
                                catch (Exception ex)
                                {
                                    TaskDialog.Show("Dimension Error", 
                                        $"Failed to create dimension {dimData.Id}: {ex.Message}");
                                }
                            }

                            trans.Commit();
                        }
                    }

                    // Report validation results
                    string validationReport = $"Dimension Validation Results:\n" +
                                            $"Total dimensions: {totalDimensions}\n" +
                                            $"Successfully created: {validatedCount}\n" +
                                            $"Deviations found: {deviationCount}";
                    
                    TaskDialog.Show("Validation Report", validationReport);
                }

                TaskDialog.Show("Success", 
                    $"As-built model created successfully\n" +
                    $"Levels: {buildingData.Levels.Count}\n" +
                    $"Total walls: {buildingData.Levels.Sum(l => l.Walls.Count)}");

                return Result.Succeeded;
            }
            catch (Exception ex)
            {
                message = ex.Message;
                TaskDialog.Show("Error", $"Command failed: {ex.Message}\n{ex.StackTrace}");
                return Result.Failed;
            }
        }
    }
}