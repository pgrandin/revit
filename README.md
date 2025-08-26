# As-Built Reconstruction for Revit

This project creates accurate as-built models in Revit from field measurements.

## Overview

The AsBuilt add-in takes measured dimensions from an existing building and creates a precise Revit model, including:
- Multiple levels with correct elevations
- Exterior and interior walls with proper materials
- Doors, windows, and openings at measured locations
- Accurate wall compositions (concrete, framing, insulation, finishes)

## Data Format

Building measurements are stored in `measurements.json` with:
- Wall start/end coordinates in feet
- Wall thickness and height
- Opening locations, sizes, and sill heights
- Material definitions with layer compositions

## Build Instructions

1. Open `AsBuilt.sln` in Visual Studio
2. Restore NuGet packages (Newtonsoft.Json)
3. Build in Debug or Release mode
4. The post-build event copies files to Revit addins folder

## Usage

1. Start Revit 2023
2. Open a new or existing project
3. Run the "As-Built Model" command from the Add-Ins tab
4. The model will be created from measurements.json

## Architecture

- **AsBuiltCommand**: Main entry point and orchestration
- **Models**: Data structures matching JSON schema
- **Services**:
  - `LevelBuilder`: Creates and manages floor levels
  - `MaterialService`: Sets up wall types with proper layers
  - `WallBuilder`: Creates walls from measurements
  - `OpeningBuilder`: Adds doors, windows, and openings

## Key Features

- Measurement-based approach (not parametric generation)
- Preserves field conditions and actual dimensions
- Handles non-orthogonal walls
- Creates proper wall joins at corners
- Supports multiple wall compositions
- **Dimension validation with visual feedback**:
  - Color-coded dimensions based on deviation from expected values
  - Black: Verified (±0.25")
  - Dark gray: Within tolerance (±0.5")
  - Brown: Minor deviation (±1.0")
  - Red: Major deviation (>1.0")
  - Light gray: Unverified (no expected value)