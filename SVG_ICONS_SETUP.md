# SVG Icons Setup for CmdPulse

## 📍 File Locations

The SVG icon files have been created in your project:

```
CmdPulse/
├── Assets/
│   ├── folder.svg          ← Folder icon for directories
│   └── calculator.svg      ← Calculator icon for math results
└── ...
```

## 📦 Where to Place the Files

### Option 1: **Project Folder Structure** (Recommended)
Place the SVG files in your project directory:

```
C:\Users\[YourUser]\dev\projects\CmdPulse\
└── CmdPulse\
    └── Assets\
        ├── folder.svg
        └── calculator.svg
```

### Option 2: **Output Directory**
When you build, the files will be copied to:
```
bin\Debug\net10.0\
└── Assets\
    ├── folder.svg
    └── calculator.svg
```

### Option 3: **Resource in Project File**
Add to your `.csproj` file to automatically copy:
```xml
<ItemGroup>
    <Content Include="Assets\folder.svg">
        <CopyToOutputDirectory>PreserveNewest</CopyToOutputDirectory>
    </Content>
    <Content Include="Assets\calculator.svg">
        <CopyToOutputDirectory>PreserveNewest</CopyToOutputDirectory>
    </Content>
</ItemGroup>
```

## 📁 Current SVG Files

### folder.svg
```svg
<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.5" stroke-linecap="round" stroke-linejoin="round">
  <path d="M22 19a2 2 0 0 1-2 2H4a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h5l2 3h9a2 2 0 0 1 2 2z"></path>
</svg>
```

**Usage:** Automatically loaded for folder icons when displaying directories

### calculator.svg
```svg
<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.5" stroke-linecap="round" stroke-linejoin="round">
  <rect x="4" y="2" width="16" height="20" rx="2" ry="2"></rect>
  <rect x="8" y="6" width="8" height="4" fill="currentColor" opacity="0.1"></rect>
  <line x1="8" y1="15" x2="16" y2="15"></line>
  <line x1="8" y1="18" x2="16" y2="18"></line>
</svg>
```

**Usage:** Automatically loaded for calculator math results

## 🎨 Icon Styling

Both icons use:
- **Color:** `currentColor` - adapts to your theme colors
- **Stroke:** 1.5px - clean, modern look
- **Style:** Windows 11 minimalist design

## 🔄 How It Works

1. **Folder Icons**: When displaying directories, `IconExtractor.GetIcon()` loads the SVG and renders it as a bitmap
2. **Calculator Icons**: When displaying calculation results, `CalculatorProvider.CreateCalculatorIcon()` loads the SVG

## ⚙️ Project Configuration

Your `.csproj` should have these files included. If they're not automatically copied:

1. Right-click `Assets` folder in Solution Explorer
2. Select **Properties**
3. Set **Copy to Output Directory** → **Copy if newer**

## 📝 Customizing Icons

To change the icons:

1. Edit `Assets/folder.svg` or `Assets/calculator.svg`
2. Keep the `viewBox="0 0 24 24"` attribute
3. Use `currentColor` for colors to match your theme
4. Rebuild the project

## ✅ Verification

After placing the files, verify:
- [ ] `Assets/folder.svg` exists
- [ ] `Assets/calculator.svg` exists
- [ ] Run the app with Alt+Space
- [ ] Check that folder icons appear in search results
- [ ] Check that calculator results show the calculator icon

## 🐛 Troubleshooting

**Icons not showing:**
1. Check file paths are correct
2. Ensure `.csproj` includes the files
3. Verify `bin\Debug\net10.0\Assets\` contains the SVGs
4. Restart Visual Studio

**Icons look wrong:**
1. Check the SVG syntax
2. Verify `viewBox="0 0 24 24"`
3. Use `currentColor` for dynamic coloring

---

**Files Location Summary:**
- Source: `CmdPulse\Assets\folder.svg` and `CmdPulse\Assets\calculator.svg`
- Runtime: `bin\Debug\net10.0\Assets\folder.svg` and `bin\Debug\net10.0\Assets\calculator.svg`
