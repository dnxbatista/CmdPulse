# CmdPulse Troubleshooting Guide

## Hotkey Not Working (Alt + Space)

### Problem: The app doesn't open when pressing Alt + Space

**Possible causes and solutions:**

1. **Another application is using Alt + Space**
   - Some applications like Windows PowerToys, Alfred (if installed), or other launchers might be using this hotkey
   - Check if you have PowerToys Run or similar software running
   - Solution: Close conflicting applications and restart CmdPulse

2. **App needs to be restarted**
   - First launch: You might see a message box appear briefly - this is normal
   - Solution: Close the app completely and restart it

3. **Permission issues**
   - Some Windows security settings might block global hotkeys
   - Solution: Try running CmdPulse as administrator (right-click > Run as administrator)

4. **The app crashed silently**
   - Check Task Manager to see if CmdPulse.exe is running
   - Solution: Restart the application

### How to verify the app is running:

1. Look for CmdPulse in Task Manager (Ctrl + Shift + Esc)
2. You should NOT see it in the taskbar (it runs in the background)
3. If you see an error message when starting, it means the hotkey registration failed

### Debug steps:

1. **Close all launcher applications** (PowerToys, etc.)
2. **Restart CmdPulse**
3. **Look for error messages** when the app starts
4. If you see a window flash and disappear, that's normal - it's hiding itself
5. **Wait 2-3 seconds** after launch before trying the hotkey (indexing needs to start)
6. **Press Alt + Space**

### Alternative hotkey (if you want to change it):

Edit `GlobalHotKeyManager.cs` and change:
```csharp
private const uint VK_SPACE = 0x20;  // Change to another key code
private const uint MOD_ALT = 0x0001; // Change modifier (CTRL = 0x0002, SHIFT = 0x0004)
```

Common key codes:
- `0x20` = Space
- `0x41` = A
- `0x4B` = K
- `0x51` = Q

## Performance Issues

### File search is slow
- Initial indexing happens on first launch (2-10 seconds depending on file count)
- Subsequent searches should be instant
- The app indexes: Desktop, Documents, Downloads, and Program Files

### Want to change indexed folders?
Edit `FileSearchProvider.cs` in the `GetSearchPaths()` method

## Common Questions

**Q: Why does the window flash on startup?**
A: This is normal - the window needs to be rendered once before it can hide itself and register the hotkey.

**Q: Can I keep the window open?**
A: No, by design it hides when you click away. Press Alt + Space again to reopen.

**Q: Can I change the theme?**
A: Yes! Edit `DarkTheme.xaml` or create a new theme file. The system is designed to be extensible.

**Q: How do I exit the app completely?**
A: Close it from Task Manager or add a system tray icon with an exit option (feature can be added).
