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
                            ViewPlan.Create(doc, viewFamilyType.Id, level.Id);
                        }
                    }
                    
                    trans.Commit();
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