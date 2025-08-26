using System.Collections.Generic;
using System.Linq;
using Autodesk.Revit.DB;
using AsBuilt.Models;

namespace AsBuilt.Services
{
    public class LevelBuilder
    {
        private readonly Document _doc;
        private Dictionary<string, Level> _levels;

        public LevelBuilder(Document doc)
        {
            _doc = doc;
            _levels = new Dictionary<string, Level>();
        }

        public void CreateLevels(List<LevelData> levelDataList)
        {
            // Get existing levels
            var existingLevels = new FilteredElementCollector(_doc)
                .OfClass(typeof(Level))
                .Cast<Level>()
                .ToList();

            // Delete default Level 2 if it exists
            var level2 = existingLevels.FirstOrDefault(l => l.Name == "Level 2");
            if (level2 != null)
            {
                _doc.Delete(level2.Id);
                existingLevels.Remove(level2);
            }

            foreach (var levelData in levelDataList)
            {
                // Check if level already exists at this elevation
                Level existingLevel = existingLevels.FirstOrDefault(l => 
                    System.Math.Abs(l.Elevation - levelData.Elevation) < 0.01);

                if (existingLevel != null)
                {
                    // Rename existing level if needed
                    if (existingLevel.Name != levelData.Name)
                    {
                        existingLevel.Name = levelData.Name;
                    }
                    _levels[levelData.Name] = existingLevel;
                }
                else
                {
                    // Create new level
                    Level newLevel = Level.Create(_doc, levelData.Elevation);
                    newLevel.Name = levelData.Name;
                    _levels[levelData.Name] = newLevel;
                }
            }

            // Create Roof level if not in data
            if (!_levels.ContainsKey("Roof"))
            {
                double maxElevation = levelDataList.Max(l => l.Elevation + l.FloorToFloor);
                Level roofLevel = Level.Create(_doc, maxElevation);
                roofLevel.Name = "Roof";
                _levels["Roof"] = roofLevel;
            }
        }

        public Level GetLevelByName(string name)
        {
            if (_levels.ContainsKey(name))
            {
                return _levels[name];
            }

            // Try to find in document
            return new FilteredElementCollector(_doc)
                .OfClass(typeof(Level))
                .Cast<Level>()
                .FirstOrDefault(l => l.Name == name);
        }

        public Level GetLevelAbove(Level currentLevel)
        {
            var allLevels = new FilteredElementCollector(_doc)
                .OfClass(typeof(Level))
                .Cast<Level>()
                .OrderBy(l => l.Elevation)
                .ToList();

            int currentIndex = allLevels.IndexOf(currentLevel);
            if (currentIndex >= 0 && currentIndex < allLevels.Count - 1)
            {
                return allLevels[currentIndex + 1];
            }

            return null;
        }
    }
}