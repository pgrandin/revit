using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using AsBuilt.Models;

namespace AsBuilt.Services
{
    public class DimensionValidator
    {
        private readonly Document _doc;
        private Dictionary<string, DimensionType> _dimensionTypes;
        
        public enum ValidationStatus
        {
            Verified,           // Exact match or within tight tolerance
            WithinTolerance,    // Within acceptable tolerance
            MinorDeviation,     // Small deviation
            MajorDeviation,     // Large deviation  
            Unverified          // No expected value to compare
        }

        public class ValidationResult
        {
            public ValidationStatus Status { get; set; }
            public double? Expected { get; set; }
            public double Actual { get; set; }
            public double Deviation { get; set; }
            public string Message { get; set; }
        }

        public DimensionValidator(Document doc)
        {
            _doc = doc;
            _dimensionTypes = new Dictionary<string, DimensionType>();
        }

        public void SetupDimensionTypes()
        {
            // Get base dimension type
            var baseDimType = new FilteredElementCollector(_doc)
                .OfClass(typeof(DimensionType))
                .Cast<DimensionType>()
                .FirstOrDefault();

            if (baseDimType == null)
            {
                throw new InvalidOperationException("No dimension types found in project");
            }

            // Create validation dimension types with different colors
            var types = new[]
            {
                ("DIM_Verified", 0),        // Black - exact or very close
                ("DIM_WithinTolerance", 64), // Dark gray - acceptable
                ("DIM_MinorDeviation", 125), // Orange/brown - minor issue
                ("DIM_MajorDeviation", 255), // Red - major issue
                ("DIM_Unverified", 192)      // Light gray - no comparison
            };

            foreach (var (name, colorValue) in types)
            {
                try
                {
                    // Check if type already exists
                    var existingType = new FilteredElementCollector(_doc)
                        .OfClass(typeof(DimensionType))
                        .Cast<DimensionType>()
                        .FirstOrDefault(dt => dt.Name == name);

                    if (existingType != null)
                    {
                        _dimensionTypes[name] = existingType;
                    }
                    else
                    {
                        var newType = baseDimType.Duplicate(name) as DimensionType;
                        
                        // Try to set color parameter if it exists
                        var colorParam = newType.LookupParameter("Color") ?? 
                                        newType.get_Parameter(BuiltInParameter.LINE_COLOR);
                        if (colorParam != null && !colorParam.IsReadOnly)
                        {
                            colorParam.Set(colorValue);
                        }

                        _dimensionTypes[name] = newType;
                    }
                }
                catch (Exception ex)
                {
                    TaskDialog.Show("Dimension Type Warning", 
                        $"Could not create dimension type '{name}': {ex.Message}");
                }
            }
        }

        public ValidationResult ValidateDimension(double actual, double? expected, double tolerance = 0.25)
        {
            var result = new ValidationResult
            {
                Actual = actual,
                Expected = expected
            };

            if (!expected.HasValue)
            {
                result.Status = ValidationStatus.Unverified;
                result.Deviation = 0;
                result.Message = "No expected value";
                return result;
            }

            result.Deviation = Math.Abs(actual - expected.Value);
            
            // Convert to inches for comparison (assuming feet input)
            double deviationInches = result.Deviation * 12;

            if (deviationInches <= 0.25)
            {
                result.Status = ValidationStatus.Verified;
                result.Message = "Verified";
            }
            else if (deviationInches <= tolerance * 12)
            {
                result.Status = ValidationStatus.WithinTolerance;
                result.Message = $"Within tolerance (±{deviationInches:F1}\")";
            }
            else if (deviationInches <= tolerance * 24)
            {
                result.Status = ValidationStatus.MinorDeviation;
                result.Message = $"Minor deviation: {deviationInches:F1}\"";
            }
            else
            {
                result.Status = ValidationStatus.MajorDeviation;
                result.Message = $"Major deviation: {deviationInches:F1}\"";
            }

            return result;
        }

        public Dimension CreateValidatedDimension(
            View view, 
            XYZ point1, 
            XYZ point2, 
            XYZ direction,
            double? expectedValue,
            string label = null)
        {
            try
            {
                // Create reference array for dimension
                var refs = GetReferencesAtPoints(view, point1, point2, direction);
                if (refs == null || refs.Size < 2)
                {
                    TaskDialog.Show("Dimension Error", 
                        $"Could not find surfaces to dimension at {point1}");
                    return null;
                }

                // Create dimension line
                Line dimLine = Line.CreateBound(point1, point1.Add(direction.Multiply(1.0)));
                
                // Create the dimension
                Dimension dim = _doc.Create.NewDimension(view, dimLine, refs);
                
                if (dim == null) return null;

                // Get actual measured value
                double actualValue = GetDimensionValue(dim);
                
                // Validate against expected
                var validation = ValidateDimension(actualValue, expectedValue);
                
                // Apply appropriate dimension type based on validation
                ApplyValidationStyle(dim, validation);
                
                // Add metadata
                AddValidationMetadata(dim, validation, label);

                return dim;
            }
            catch (Exception ex)
            {
                TaskDialog.Show("Dimension Creation Error", ex.Message);
                return null;
            }
        }

        private ReferenceArray GetReferencesAtPoints(View view, XYZ pt1, XYZ pt2, XYZ direction)
        {
            var refs = new ReferenceArray();

            // Create a 3D view for ray casting if needed
            ViewFamilyType viewFamilyType = new FilteredElementCollector(_doc)
                .OfClass(typeof(ViewFamilyType))
                .Cast<ViewFamilyType>()
                .FirstOrDefault(vft => vft.ViewFamily == ViewFamily.ThreeDimensional);

            View3D view3D = null;
            bool createdView = false;

            try
            {
                // Use existing 3D view or create temporary one
                view3D = new FilteredElementCollector(_doc)
                    .OfClass(typeof(View3D))
                    .Cast<View3D>()
                    .FirstOrDefault(v => !v.IsTemplate);

                if (view3D == null)
                {
                    view3D = View3D.CreateIsometric(_doc, viewFamilyType.Id);
                    createdView = true;
                }

                // Set up categories to intersect
                var builtInCats = new List<BuiltInCategory>
                {
                    BuiltInCategory.OST_Walls,
                    BuiltInCategory.OST_Floors,
                    BuiltInCategory.OST_Roofs,
                    BuiltInCategory.OST_Ceilings
                };

                var filter = new ElementMulticategoryFilter(builtInCats);
                var intersector = new ReferenceIntersector(filter, FindReferenceTarget.Face, view3D);

                // Find references at both points
                var ref1 = intersector.FindNearest(pt1, direction);
                var ref2 = intersector.FindNearest(pt2, direction.Negate());

                if (ref1 != null) refs.Append(ref1.GetReference());
                if (ref2 != null) refs.Append(ref2.GetReference());

                return refs;
            }
            finally
            {
                // Clean up temporary view if created
                if (createdView && view3D != null)
                {
                    _doc.Delete(view3D.Id);
                }
            }
        }

        private double GetDimensionValue(Dimension dim)
        {
            // Get the actual numeric value of the dimension
            if (dim.Value.HasValue)
            {
                return dim.Value.Value;
            }

            // Try to parse from string if needed
            string valueString = dim.ValueString;
            if (!string.IsNullOrEmpty(valueString))
            {
                // Parse feet and inches format
                return ParseDimensionString(valueString);
            }

            return 0;
        }

        private double ParseDimensionString(string dimString)
        {
            // Simple parser for feet-inches format (e.g., "12'-6\"")
            try
            {
                dimString = dimString.Replace(" ", "");
                double totalFeet = 0;

                if (dimString.Contains("'"))
                {
                    var parts = dimString.Split('\'');
                    totalFeet = double.Parse(parts[0]);
                    
                    if (parts.Length > 1 && parts[1].Contains("\""))
                    {
                        var inches = parts[1].Replace("\"", "");
                        if (inches.Contains("/"))
                        {
                            // Handle fractions
                            var fractionParts = inches.Split(' ');
                            if (fractionParts.Length > 0)
                            {
                                double wholeInches = 0;
                                string fractionPart = fractionParts[0];
                                
                                if (fractionParts.Length == 2)
                                {
                                    wholeInches = double.Parse(fractionParts[0]);
                                    fractionPart = fractionParts[1];
                                }
                                
                                if (fractionPart.Contains("/"))
                                {
                                    var fraction = fractionPart.Split('/');
                                    double numerator = double.Parse(fraction[0]);
                                    double denominator = double.Parse(fraction[1]);
                                    totalFeet += (wholeInches + numerator / denominator) / 12.0;
                                }
                            }
                        }
                        else if (!string.IsNullOrEmpty(inches))
                        {
                            totalFeet += double.Parse(inches) / 12.0;
                        }
                    }
                }

                return totalFeet;
            }
            catch
            {
                return 0;
            }
        }

        private void ApplyValidationStyle(Dimension dim, ValidationResult validation)
        {
            string typeName = validation.Status switch
            {
                ValidationStatus.Verified => "DIM_Verified",
                ValidationStatus.WithinTolerance => "DIM_WithinTolerance",
                ValidationStatus.MinorDeviation => "DIM_MinorDeviation",
                ValidationStatus.MajorDeviation => "DIM_MajorDeviation",
                ValidationStatus.Unverified => "DIM_Unverified",
                _ => "DIM_Unverified"
            };

            if (_dimensionTypes.ContainsKey(typeName))
            {
                dim.DimensionType = _dimensionTypes[typeName];
            }
        }

        private void AddValidationMetadata(Dimension dim, ValidationResult validation, string label)
        {
            try
            {
                // Add comment with validation info
                var commentParam = dim.get_Parameter(BuiltInParameter.ALL_MODEL_INSTANCE_COMMENTS);
                if (commentParam != null && !commentParam.IsReadOnly)
                {
                    string comment = $"{validation.Message}";
                    if (!string.IsNullOrEmpty(label))
                    {
                        comment = $"{label}: {comment}";
                    }
                    if (validation.Expected.HasValue)
                    {
                        comment += $" (Expected: {FormatDimension(validation.Expected.Value)})";
                    }
                    commentParam.Set(comment);
                }

                // If major deviation, add below text
                if (validation.Status == ValidationStatus.MajorDeviation && validation.Expected.HasValue)
                {
                    dim.Below = $"exp: {FormatDimension(validation.Expected.Value)}";
                }
            }
            catch
            {
                // Ignore metadata errors
            }
        }

        private string FormatDimension(double feet)
        {
            int wholeFeet = (int)Math.Floor(feet);
            double inches = (feet - wholeFeet) * 12;
            int wholeInches = (int)Math.Floor(inches);
            double fractionInches = inches - wholeInches;

            // Round to nearest 1/8"
            int eighths = (int)Math.Round(fractionInches * 8);
            
            if (eighths == 8)
            {
                wholeInches++;
                eighths = 0;
            }

            if (wholeInches == 12)
            {
                wholeFeet++;
                wholeInches = 0;
            }

            string result = $"{wholeFeet}'";
            if (wholeInches > 0 || eighths > 0)
            {
                result += $"-{wholeInches}";
                if (eighths > 0)
                {
                    result += $" {eighths}/8";
                }
                result += "\"";
            }

            return result;
        }

        public void CreateDimensionLegend(ViewSheet sheet)
        {
            try
            {
                // Create drafting view for legend
                ViewFamilyType draftingType = new FilteredElementCollector(_doc)
                    .OfClass(typeof(ViewFamilyType))
                    .Cast<ViewFamilyType>()
                    .FirstOrDefault(vft => vft.ViewFamily == ViewFamily.Drafting);

                ViewDrafting legend = ViewDrafting.Create(_doc, draftingType.Id);
                legend.Name = "Dimension Validation Legend";
                legend.Scale = 48; // 1/4" = 1'-0"

                // Add legend content
                double yOffset = 0;
                var textType = new FilteredElementCollector(_doc)
                    .OfClass(typeof(TextNoteType))
                    .Cast<TextNoteType>()
                    .FirstOrDefault();

                var legendItems = new[]
                {
                    ("DIMENSION VALIDATION LEGEND", ""),
                    ("", ""),
                    ("Black - Verified (±0.25\")", "DIM_Verified"),
                    ("Dark Gray - Within Tolerance (±0.5\")", "DIM_WithinTolerance"),
                    ("Brown - Minor Deviation (±1.0\")", "DIM_MinorDeviation"),
                    ("Red - Major Deviation (>1.0\")", "DIM_MajorDeviation"),
                    ("Light Gray - Unverified", "DIM_Unverified")
                };

                foreach (var (text, dimType) in legendItems)
                {
                    if (!string.IsNullOrEmpty(text))
                    {
                        TextNote.Create(_doc, legend.Id, 
                            new XYZ(0, yOffset, 0), text, textType.Id);
                    }
                    yOffset -= 0.25; // Move down for next line
                }

                // Place legend on sheet
                XYZ legendLocation = new XYZ(2.5, 0.5, 0); // Bottom right corner
                Viewport.Create(_doc, sheet.Id, legend.Id, legendLocation);
            }
            catch (Exception ex)
            {
                TaskDialog.Show("Legend Creation Warning", 
                    $"Could not create dimension legend: {ex.Message}");
            }
        }
    }
}