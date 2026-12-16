# Application-specific Circles

1. Select a mouse in **Devices**, then **Customize Circle**.
2. **Add Profile** is in the top-right of the editor. Choose **General Profile** to edit the selected mouse's fallback Circle, or **Application Profile** to open the searchable app list inside the workspace. The mouse inspector's **+ Add app** opens the same flow.
3. Select a new app and choose **Choose starting layout**. Preview the **Default** layout, an additional app template when available, **Start with a blank profile**, or **Copy this mouse's general layout**. Choose **Use layout** to open the editor. An existing app starts with **Keep current layout** selected. Use **Circle for** to edit its draft directly. For **General Profile**, the same chooser offers the system default, a blank layout, or the current layout. Each mouse has one general Circle. Click **Save changes** to keep the edited layout.
4. Keep **Switch Circle automatically with the active app** enabled for automatic switching. Drag actions onto the Circle and choose **Save changes**. Nothing is written when browsing or cancelling the picker; closing a changed editor offers to discard its draft.
5. Assign Click Circle to a supported button for this mouse and turn on **Mouse actions**. The same button opens the app-specific Circle when that app is in front; other apps use **All applications**. Other mice keep their own profiles.

**Add Profile > Import Profile** reads an exported `.moushift-circle` file into the currently selected profile. Review the destination, then use **Undo** to revert or **Save changes** to keep it. Mouse button assignments are stored separately.

The editor's **Circle for** selector chooses what to edit, not the foreground app. **Switch with active app** controls automatic Circle switching for this mouse. When disabled, the adjacent selector chooses a fixed Circle. Existing saved switching preferences are preserved unless explicitly changed.

## Manage Circles across mice

Open **Circles** in the top navigation to see each mouse's fallback and application layouts. Saved profiles remain available when the mouse is disconnected. Select a layout and choose **Save as template** to keep a named copy under **My templates**.

Select a template, choose its application and turn on the destination mice. **Review and apply** lists the layouts that will be created or replaced. Applying changes only the selected Circle layouts. Personal templates show their linked mice under **Used by**. Saving a template edit updates those links together. Editing a linked layout on a single mouse offers to make that Circle independent.

## Office templates

Word and Excel both start with Copy, Paste, Undo, and Redo in the same four positions. The remaining four positions depend on the desktop app.

| Template | Extra actions |
| --- | --- |
| Word | Find, Replace, Add comment, Insert link |
| Excel | Toggle filters, AutoSum, Format cells, Insert today's date |

The shortcuts use Microsoft Office's Windows defaults for a US keyboard. Custom Office bindings, localized editions and other keyboard layouts can require different shortcuts. For example, Excel uses Alt+= for AutoSum and Ctrl+; for today's date. Adjust the corresponding shortcut for your setup. [Word shortcuts](https://support.microsoft.com/en-us/accessibility/word/keyboard-shortcuts-in-word) · [Excel shortcuts](https://support.microsoft.com/en-us/accessibility/excel/keyboard-shortcuts-in-excel)

## More built-in desktop templates

| Template | Actions to try |
| --- | --- |
| Word – Review | Add a comment, track changes, copy and paste formatting, check spelling, find text, jump to either end of the document |
| Excel – Data editing | Paste values only, Paste Special, toggle filters, format cells, edit a cell, fill down or right, go to a cell |
| Microsoft Teams – Meeting | Top toggles the microphone, right raises or lowers your hand, bottom toggles the camera, and left opens the sharing chooser. Four positions are free. Use the desktop meeting window. [Microsoft Teams shortcuts](https://support.microsoft.com/en-us/accessibility/teams/keyboard-shortcuts-for-microsoft-teams) |
| Slack | Jump to a conversation, search, compose a message, open threads or activity, move between unread conversations |
| Visual Studio Code | Command Palette, Quick Open, workspace search, definition, references, rename symbol, sidebar, Explorer |
| Notion | Search the workspace, find in page, copy a page link, open a new page or window, toggle theme, bold or italic |
| Google Chrome | Search tabs, bookmark manager. Chrome task manager is in the library. |
| Microsoft Edge | Read aloud, Favorites. Immersive Reader is available in the library for supported pages. |
| Mozilla Firefox | Take screenshot, bookmarks library. The bookmarks sidebar is also in the library. |
| Brave | Show the Shields report for the current site, bookmark manager |
| Opera | Snapshot, bookmarks. Opera settings and messenger shortcuts are in the library. |
| Opera GX | Bookmarks, GX Control (RAM and CPU controls) |
| Codex | Dictation at the top, new chat on the right, and a new built-in browser tab between them |
| Claude | Windows voice typing at the top and a new chat on the right in Chat mode |
| Grok (web) | Windows voice typing at the top and Open Grok on the right. Choose Chrome, Edge, Firefox, Brave, Opera or Opera GX. The profile applies to all tabs in that browser. The built-in action opens Grok in the active browser. |
| Kimi | Windows voice typing at the top and New chat on the right in Kimi Chat |
| ZCode | Voice input at the top, New task on the right, command center, terminal, model menu, sidebar, find and open workspace |

For Windows voice typing, click the message field before opening the Circle. Codex and ZCode use their own dictation shortcut. See [Windows voice typing](https://support.microsoft.com/en-us/accessibility/windows/use-voice-typing-to-talk-instead-of-type-on-your-pc), [Kimi Chat](https://www.kimi.com/en?agent=1) and [ZCode shortcuts](https://zcode.z.ai/en/docs/keyboard-shortcuts).

The named templates target the Windows desktop executable. Chrome uses the same layout across its tabs. Slack and Notion can use separate profiles when their desktop apps are running. Shortcuts use application defaults.

Word's **Add comment**, **Copy formatting** and **Paste formatting**, and Excel's **Paste values only**, run as native Office commands in the foreground Office window. An existing **Add comment** slot with its original assignment picks up the fix on restart. Applying a preset is optional. For a comparison on another mouse, save the existing layout as a personal template before replacing it.

## Browser Circles

On a mouse with a Circle trigger, choose **Customize Circle → Add Profile → Application Profile**. Pick the browser, keep its default starting layout, enable **Switch with active app**, then save. Repeat for each browser and mouse you want to configure. Selecting an existing profile initially keeps its current layout. The six presets share Copy, Paste, Back, Forward, New tab and Reopen closed tab. Chrome, Brave and Firefox use Ctrl+Shift+O for bookmarks, Edge uses it for Favorites, and Opera and GX use Ctrl+Shift+B.

In a browser profile, **Action library → System Actions** includes browser commands and **Social sites** and **Work sites** (GitHub, Gmail and Google Drive). Drag a site onto a position or into a folder. Moushift passes the site directly to the active browser's executable, which chooses the receiving window and profile. External links can open in a regular window even when the Circle was used in a private window. The site icons are bundled with Moushift and require no network during Circle display.

New browser layouts put **New tab** at the top, **Back** on the left, **Forward** on the right, and the browser-specific action at the upper left. In an existing layout, drag an individual action from the library to keep your other positions.

[Chrome tab search](https://support.google.com/chrome/answer/2391819?hl=en) opens with Ctrl+Shift+A. Firefox's [Take screenshot](https://support.mozilla.org/en-US/kb/take-screenshots-firefox) and [Opera Snapshot](https://www.opera.com/features/snapshot) open a selection tool on supported pages. In Brave, open a website and choose **Show Shields report** to see its site protection details. The action targets the Shields button in the address bar. [Brave Shields](https://support.brave.app/hc/en-us/articles/360022806212-How-do-I-use-Shields-while-browsing/)

Opera and Opera GX also offer **Opera sidebar · set shortcut**. Enable the panel you want in Opera's sidebar, use **Configure Opera shortcuts** to assign its Open command, then enter the same combination when placing the Moushift action. For example, the Instagram panel and the Instagram website are separate actions. **Toggle last used messenger** uses Ctrl+Shift+M with Opera's default bindings. GX Control activates the native GX Control sidebar button. Enable that button in Opera GX's sidebar setup to use this action.

Bundled site icon sources: [X](https://abs.twimg.com/responsive-web/client-web/icon-ios.77d25eba.png), [Instagram](https://static.cdninstagram.com/rsrc.php/y4/r/QaBlI0OZiks.ico), [Twitch](https://assets.twitch.tv/assets/favicon-32-5c61aa63605bca4f740d.png), [Discord status page](https://discordstatus.com/), [TikTok](https://www.tiktok.com/favicon.ico), [YouTube](https://www.youtube.com/s/desktop/c52980d1/img/favicon_96x96.png) and [WhatsApp](https://static.whatsapp.net/rsrc.php/yd/r/PfkSLByWV8O.webp). Work site icons come from [GitHub](https://github.githubassets.com/images/modules/logos_page/GitHub-Mark.png), [Gmail](https://ssl.gstatic.com/images/branding/product/2x/gmail_2020q4_48dp.png) and [Google Drive](https://ssl.gstatic.com/images/branding/product/2x/drive_2020q4_48dp.png). These marks identify their respective services.

Windows shortcut references: [Chrome](https://support.google.com/chrome/answer/157179?hl=en), [Edge](https://support.microsoft.com/en-us/edge/keyboard-shortcuts-in-microsoft-edge), [Firefox](https://support.mozilla.org/en-US/kb/keyboard-shortcuts-perform-firefox-tasks-quickly), [Brave](https://support.brave.app/hc/en-us/articles/360032272171-What-keyboard-shortcuts-can-I-use-in-Brave), [Opera](https://help.opera.com/en/faq/) and [GX Control](https://www.opera.com/gx/features/gx-control).

## App discovery and limits

Discovery is read-only, asynchronous and local: Windows AppsFolder, current-user/machine App Paths, registered package manifests and windowed running applications. It does not launch applications, install dependencies, scan the entire disk, upload an inventory or change registry settings. Entries are merged by executable path, not display name. Protected entries can be skipped; unresolved entries are shown with Browse instructions and cannot create a broken profile.

Windows does not expose every program through one complete list. Use **Refresh list** after opening a missing portable app, or **Browse for an app** to select its executable. A running launcher and the actual application may be different executables: select the process that owns the application window. App matching uses the foreground executable path, not browser tabs, websites or document names. Some hosted Store apps do not expose their own foreground executable, and a package update can move its executable; these cases may need reselecting the executable and are not universally supported.

Windows references: [App Paths registration](https://learn.microsoft.com/en-us/windows/win32/shell/app-registration), [package enumeration](https://learn.microsoft.com/en-us/windows/win32/api/appmodel/nf-appmodel-getpackagesbypackagefamily), [package locations](https://learn.microsoft.com/en-us/windows/win32/api/appmodel/nf-appmodel-getpackagepathbyfullname).

Verification uses isolated settings and fixtures for profile independence, fallback, trigger inheritance, duplicate selection, draft persistence and the inline picker. A read-only local discovery diagnostic is available with `dotnet run --project tests/Clickloom.Windows.Tests -c Release -- --application-discovery`. It prints counts only. These checks do not establish live foreground switching for every installed application.
