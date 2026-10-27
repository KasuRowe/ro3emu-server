using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace Ro3Emu.ClientHooks
{
    /// <summary>
    /// A local item picker (inferred UI) for UI_Sys_GMPanelCtrl's GmOpAddItem entry. Wraps _refreshGMContent and keeps
    /// the original panel available through Back. Sends LC_DAL_GM.SendGM exactly as _onClickEnter does (30300).
    /// State belongs to the Lua manager's component, so a new LuaEnv never shares a catalogue or panel controller.
    /// </summary>
    public sealed partial class GmItemBrowser : MonoBehaviour
    {
        private const string AddItemScript = "GmOpAddItem";
        private GmItemCatalog _catalog = new();
        private Obf_R.Obf_ff _global, _controller, _database, _dal, _pb;
        private Obf_R.Obf_Ef _originalRefresh, _originalEnter, _originalReset, _rawGet;
        private LuaPatches.SelfMethod _refreshWrapper, _enterWrapper, _resetWrapper;
        private Func<string, string> _translate;
        private Coroutine _loading;
        private bool _loaded, _dismissed, _loadFailed;
        private readonly Dictionary<int, string> _typeNames = [], _qualityNames = [];

        internal static void Install(LA_LuaManager manager, Obf_R.Obf_ff global)
        {
            var browser = manager.GetComponent<GmItemBrowser>();
            if (browser == null) browser = manager.gameObject.AddComponent<GmItemBrowser>();
            browser.Initialize(manager, global);
        }

        private void Initialize(LA_LuaManager manager, Obf_R.Obf_ff global)
        {
            if (_loading != null) StopCoroutine(_loading);
            _loading = null;
            if (_overlay != null) Destroy(_overlay.gameObject);
            _overlay = null;
            _catalog = new GmItemCatalog();
            _controller = null;
            _loaded = false;
            _loadFailed = false;
            _typeNames.Clear();
            _qualityNames.Clear();
            _global = global;
            _rawGet = global.Obf_RuA<Obf_R.Obf_Ef>("rawget");
            _dal = LuaPatches.Module(manager, global, "lc_dal_gm");
            _pb = LuaPatches.Module(manager, global, "pb");
            var db = global.Obf_RuA<Obf_R.Obf_ff>("Lua_DBManager");
            _database = Call(db, "GetInstance") as Obf_R.Obf_ff;
            var panel = LuaPatches.Module(manager, global, "ui_sys_gmpanelctrl");
            _originalRefresh = panel?.Obf_RuA<Obf_R.Obf_Ef>("_refreshGMContent");
            _originalEnter = panel?.Obf_RuA<Obf_R.Obf_Ef>("_onClickEnter");
            _originalReset = panel?.Obf_RuA<Obf_R.Obf_Ef>("_onClickReset");
            if (_originalRefresh == null || _originalEnter == null || _originalReset == null) return;
            _refreshWrapper = Refresh;
            _enterWrapper = Enter;
            _resetWrapper = Reset;
            panel.Obf_luA<string, LuaPatches.SelfMethod>("_refreshGMContent", _refreshWrapper);
            panel.Obf_luA<string, LuaPatches.SelfMethod>("_onClickEnter", _enterWrapper);
            panel.Obf_luA<string, LuaPatches.SelfMethod>("_onClickReset", _resetWrapper);
            var map = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("Ro3Emu.Loc.Ro3Loc"))
                .FirstOrDefault(t => t != null)?.GetMethod("Map", new[] { typeof(string) });
            _translate = map == null ? text => text : (Func<string, string>)Delegate.CreateDelegate(typeof(Func<string, string>), map);
            Debug.Log("[Ro3Emu.GmItems] item browser installed");
        }

        private void Refresh(Obf_R.Obf_ff self)
        {
            if (_overlay != null) _overlay.gameObject.SetActive(false);
            _originalRefresh.Obf_HuA(self);
            _controller = self;
            _dismissed = false;
        }

        private void Enter(Obf_R.Obf_ff self)
        {
            if (Visible) AddSelected();
            else _originalEnter.Obf_HuA(self);
        }

        private void Reset(Obf_R.Obf_ff self)
        {
            if (Visible) ResetFilters();
            else _originalReset.Obf_HuA(self);
        }

        private bool Visible => _overlay != null && _overlay.gameObject.activeInHierarchy;

        private void Update()
        {
            if (_controller == null) return;
            try
            {
                bool show = !_dismissed && _controller.Obf_RuA<object>("m_bGMPanelShow") is true && IsAddItem();
                var host = TransformOf(_controller.Obf_LuA<object>("View.m_kCANVASG_TransfContent"));
                show &= host != null && host.gameObject.activeInHierarchy;
                if (_overlay == null && show) Build(host);
                if (_overlay == null) return;
                _overlay.gameObject.SetActive(show);
                if (!show) return;
                Position(host);
                if (!_loaded && !_loadFailed && _loading == null) _loading = StartCoroutine(LoadItems());
            }
            catch (Exception e)
            {
                _dismissed = true;
                if (_overlay != null) _overlay.gameObject.SetActive(false);
                Debug.LogError("[Ro3Emu.GmItems] " + e);
            }
        }

        private bool IsAddItem()
        {
            object index = _controller.Obf_LuA<object>("Model.Property.m_iGMButtonSelectIndex");
            var buttons = _controller.Obf_RuA<Obf_R.Obf_ff>("m_kGMButtonDataList");
            var selected = index == null || buttons == null ? null : _rawGet.Obf_HuA(buttons, index)?.FirstOrDefault() as Obf_R.Obf_ff;
            if (selected == null || selected.Obf_RuA<object>("m_bCustomFunction") is true) return false;
            var config = _database?.Obf_RuA<Obf_R.Obf_ff>("m_kCFG_GMConfig");
            var entry = Call(config, "GetGM", selected.Obf_RuA<object>("m_iGMConfigId")) as Obf_R.Obf_ff;
            return entry?.Obf_RuA<string>("m_kScript") == AddItemScript;
        }

        private IEnumerator LoadItems()
        {
            var loader = ReadItems();
            while (true)
            {
                try { if (!loader.MoveNext()) break; }
                catch (Exception e)
                {
                    _loadFailed = true;
                    if (_status != null) _status.text = "Could not read the item catalogue. Use Back to enter an ID.";
                    Debug.LogError("[Ro3Emu.GmItems] " + e);
                    break;
                }
                yield return loader.Current;
            }
            (loader as IDisposable)?.Dispose();
            _loading = null;
        }

        private IEnumerator ReadItems()
        {
            var config = _database.Obf_RuA<Obf_R.Obf_ff>("m_kCFG_ItemConfig");
            // Lua_CFG_Base.GetAllIDList/GetEntryPtr; Lua_CFG_ItemConfig.GetName uses Language.Trans(_iName).
            var ids = Call(config, "GetAllIDList") as Obf_R.Obf_ff;
            if (ids == null) throw new InvalidOperationException("ItemConfig.GetAllIDList is unavailable.");
            for (int index = 1; ; index++)
            {
                object id = _rawGet.Obf_HuA(ids, index)?.FirstOrDefault();
                if (id == null) break;
                _catalog.Add(ReadItem(config, Convert.ToInt32(id, CultureInfo.InvariantCulture)));
                if (index % 100 == 0)
                {
                    if (_status != null) _status.text = "Loading items... " + index.ToString(CultureInfo.InvariantCulture);
                    yield return null;
                }
            }
            ids.Dispose();
            _loaded = true;
            _loading = null;
            if (_overlay != null) { PopulateFilters(); ApplyFilters(); }
        }

        private GmItemEntry ReadItem(Obf_R.Obf_ff config, int id)
        {
            // Use the client's typed Lua_CFG_ItemConfig view for its _iType, _iQuality and localized _iName.
            int type = Convert.ToInt32(Call(config, "GetType", id), CultureInfo.InvariantCulture);
            int quality = Convert.ToInt32(Call(config, "GetQuality", id), CultureInfo.InvariantCulture);
            string original = Call(config, "GetName", id) as string ?? "";
            string name = _translate(original);
            if (string.IsNullOrWhiteSpace(name)) name = "Item " + id.ToString(CultureInfo.InvariantCulture);
            return new GmItemEntry(id, name, original, type, ItemTypeName(type), quality, QualityName(quality));
        }

        private string ItemTypeName(int id)
        {
            if (_typeNames.TryGetValue(id, out string label)) return label;
            // Lua_GameDefine.enum_ItemType names the same _iType values Lua_CFG_ItemConfig.GetType returns.
            var types = _global.Obf_RuA<Obf_R.Obf_ff>("enum_ItemType");
            var next = _global.Obf_RuA<Obf_R.Obf_Ef>("next");
            object key = null;
            while (types != null && next != null)
            {
                var pair = next.Obf_HuA(types, key);
                if (pair == null || pair.Length < 2 || pair[0] == null) break;
                key = pair[0];
                if (LuaPatches.ToLong(pair[1]) != id) continue;
                label = System.Text.RegularExpressions.Regex.Replace(key.ToString(), "([a-z])([A-Z])", "$1 $2").Replace('_', ' ');
                _typeNames[id] = label;
                return label;
            }
            label = id.ToString(CultureInfo.InvariantCulture);
            _typeNames[id] = label;
            return label;
        }

        private string QualityName(int id)
        {
            if (_qualityNames.TryGetValue(id, out string label)) return label;
            var types = _database.Obf_RuA<Obf_R.Obf_ff>("m_kCFG_TypeConfig");
            var groupId = _global.Obf_LuA<object>("enum_TypeConfigGroupType.ItemQuality");
            string name = groupId == null ? "" : Call(types, "GetName", groupId, id) as string ?? "";
            label = string.IsNullOrWhiteSpace(name) ? id.ToString(CultureInfo.InvariantCulture) : _translate(name);
            _qualityNames[id] = label;
            return label;
        }

        private void AddSelected()
        {
            if (!_catalog.TryBuildRequest(_quantity.text, out string request))
            {
                _status.text = _catalog.Selected == null ? "Select an item first." : "Enter a positive whole quantity (up to 2147483647).";
                return;
            }
            try
            {
                // UI_Sys_GMPanelCtrl._onClickEnter: pb.enum("romsg.GmOpEnum", script), LC_DAL_GM.SendGM(op, text).
                var op = _pb?.Obf_RuA<Obf_R.Obf_Ef>("enum")?.Obf_HuA("romsg.GmOpEnum", AddItemScript)?.FirstOrDefault();
                var send = _dal?.Obf_RuA<Obf_R.Obf_Ef>("SendGM");
                if (op == null || send == null) { _status.text = "GM connection unavailable."; return; }
                send.Obf_HuA(op, request);
                _status.text = "Request sent. The server reports the result in the usual GM notice.";
            }
            catch (Exception e) { _status.text = "Could not send the request."; Debug.LogError("[Ro3Emu.GmItems] " + e); }
        }

        private static object Call(Obf_R.Obf_ff table, string method, params object[] args) =>
            table?.Obf_RuA<Obf_R.Obf_Ef>(method)?.Obf_HuA(new object[] { table }.Concat(args).ToArray())?.FirstOrDefault();

        private static Transform TransformOf(object value)
        {
            if (value is Transform transform) return transform;
            if (value is Component component) return component.transform;
            if (value is GameObject obj) return obj.transform;
            if (value is Obf_R.Obf_ff table) return Call(table, "GetTransform") as Transform;
            return value?.GetType().GetMethod("GetTransform", Type.EmptyTypes)?.Invoke(value, null) as Transform;
        }
    }
}
