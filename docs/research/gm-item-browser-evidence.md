# GM item browser evidence

The item browser is an inferred emulator UI convenience. It replaces the visible command/content area only while
the selected GM entry resolves to `GmOpAddItem`. **Back to commands** reveals the original inputs and presets.

- `UI/GM/Controllers/UI_Sys_GMPanelCtrl.lua:_refreshGMContent` resolves the selected
  `m_kGMButtonDataList[Model.Property.m_iGMButtonSelectIndex].m_iGMConfigId` with
  `Lua_DBManager:GetInstance().m_kCFG_GMConfig:GetGM`. Its `m_kScript` names the operation.
- That controller's `_onClickEnter` resolves `pb.enum("romsg.GmOpEnum", m_kScript)` and calls
  `LC_DAL_GM.SendGM(op, text)`. `Logic/Asset/LC_DAL_GM.lua:SendGM` sends `GENERAL_PROC_GM` (30300) with `gm_type`,
  `paramString`, and `gmListId`. The browser uses that same sender with the selected ID and positive quantity joined
  by a comma. Server authorization and the existing item grant/persistence path still decide the result.
- `Config/CFG/Lua_CFG_Base.lua:GetAllIDList` enumerates and sorts the keys of `m_kConfigData.m_kValues`;
  `GetEntryPtr(id)` returns its row. `Lua_CFG_ItemConfig.lua:GetName` resolves `_iName` through `Language.Trans`;
  `GetType` and `GetQuality` read `_iType` and `_iQuality`.
- `Config/Define/Lua_GameDefine.lua:enum_ItemType` names the item type values. Its
  `enum_TypeConfigGroupType.ItemQuality` identifies the quality group. `Lua_CFG_TypeConfig.lua:GetName(group, type)`
  resolves the configured label through `Language.Trans`. The browser also applies the installed `Ro3Loc.Map`
  translations before indexing names, so the displayed English names are searchable.
- `UI/GM/Views/UI_Sys_GMPanelView.lua` exposes `m_kCANVASG_TransfContent`, `m_kLOOPGRID_GMButtonList`,
  `m_kRTRANSFORM_GMContent`, and `m_kBTN_Enter`. The overlay follows their actual transforms inside the existing
  canvas, including panel scaling and dragging. Loop-grid/content transforms can grow beyond the visible panel,
  so the browser measures their fixed scroll viewports/mask ancestors, clamps to the panel bounds, and clips its
  own children. Its fixed layout scales uniformly inside that visible area. Other commands continue through the
  original controller.
- `Happyengine.UI.Framework.dll:LoopGridLayoutGroup.Awake` gets its `ScrollRect` from the content object's
  grandparent and checks that `ScrollRect.viewport` is assigned. The loop-grid transform is therefore content,
  not a fixed viewport. This explains why using its growing height pushed the browser below the menu.

Ten rows per page, case-insensitive multiword search, dropdown filters, ascending ID order, clearing selection on
filter/page changes, and positive-integer quantity validation are inferred UI policy. The catalogue comes from the
player's loaded client; no item rows or translated catalogue are embedded in the hook. Loading yields between batches
to keep the UI responsive. Read failures leave the original form available through Back.

`GmItemCatalogTests` uses invented entries to check combined filters before pagination, partial/empty pages, stable
ordering, stale-selection prevention, original/display-name search, and request quantity validation. These tests do
not establish live Unity layout or interaction.
