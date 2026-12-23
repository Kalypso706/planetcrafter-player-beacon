using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx;
using HarmonyLib;
using SpaceCraft;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

namespace PlayerBeacon
{
    [HarmonyPatch]
    [BepInPlugin(Guid, "Player Beacon", "1.0.1")]
    public sealed class Plugin : BaseUnityPlugin
    {
        const string Guid = "kalypso706.planetcrafter.playerbeacon";
        const string Channel = Guid + ".v2";
        const float MapScale = 1f/3f;
        const string Item = "PlayerBeaconModuleK706";
        static Plugin instance;
        static Sprite icon;
        static readonly Color Cyan = new Color(.18f,.94f,1f);
        Harmony harmony;
        CustomMessagingManager messages;
        float nextTick, lastReceived;
        PlayerMainController local;
        readonly Dictionary<ulong, Pin> pins = new Dictionary<ulong, Pin>();
        readonly List<Signal> signals = new List<Signal>();
        GUIStyle label;

        void Awake()
        {
            instance = this;
            harmony = new Harmony(Guid);
            harmony.PatchAll(typeof(Plugin).Assembly);
            Logger.LogInfo("Player Beacon loaded");
        }

        // Insert before the template so the original still owns the shared drop prefab lookup.
        [HarmonyPrefix, HarmonyPatch(typeof(StaticDataHandler), "LoadStaticData")]
        static void Register(List<GroupData> ___groupsData)
        {
            var groups = ___groupsData;
            if (groups.Any(x => x && x.id == Item)) return;
            GroupDataItem Find(string id) => groups.OfType<GroupDataItem>().FirstOrDefault(x => x && x.id == id);
            var chip = Find("HudCompass");
            var ingredients = new List<GroupDataItem>{Find("Aluminium"), Find("Silicon"), Find("Iridium")};
            if (!chip || ingredients.Any(x => !x))
            {
                instance.Logger.LogError("Missing suit template or ingredient. Player Beacon registration cancelled.");
                return;
            }
            var data = Instantiate(chip);
            data.name = data.id = Item;
            data.itemCategory = DataConfig.ItemCategory.Equipment;
            data.itemSubCategory = DataConfig.ItemSubCategory.Null;
            data.planetUsageType = DataConfig.GroupPlanetUsageType.CanBeUsedOnAllPlanets;
            data.equipableType = (DataConfig.EquipableType)1706;
            data.hideInCrafter = false;
            data.unlockingWorldUnit = DataConfig.WorldUnitType.Terraformation;
            data.unlockingValue = 0;
            data.terraformStageUnlock = null;
            data.unlockInPlanets = new List<PlanetData>();
            data.recipeIngredients = ingredients;
            data.craftableInList = new List<DataConfig.CraftableIn>{ DataConfig.CraftableIn.CraftStationT2 };
            data.icon = icon = MakeIcon();
            groups.Insert(groups.IndexOf(chip), data);
            instance.Logger.LogInfo("Registered Player Beacon at Craft Station T2");
        }

        [HarmonyPrefix, HarmonyPatch(typeof(Readable), "GetGroupName")]
        static bool Name(Group __0, ref string __result)
        {
            if (__0?.GetId() != Item) return true;
            __result = "Player Beacon";
            return false;
        }

        [HarmonyPrefix, HarmonyPatch(typeof(Readable), "GetGroupDescription")]
        static bool Description(Group __0, ref string __result)
        {
            if (__0?.GetId() != Item) return true;
            __result = "Equip to share your location on the map and show a beacon to other players.";
            return false;
        }

        static Sprite MakeIcon()
        {
            var tex = new Texture2D(128,128,TextureFormat.RGBA32,false);
            tex.hideFlags = HideFlags.HideAndDontSave;
            for (int y=0; y<128; ++y)
            for (int x=0; x<128; ++x)
            {
                float dx=Mathf.Abs(x-63.5f), dy=y-77;
                float radius=Mathf.Sqrt(dx*dx+dy*dy);
                Color c=Color.clear;
                if (radius<35 || (y>5 && y<65 && dx<(y-5)*.54f)) c=Cyan;
                if (radius<28) c=new Color(.025f,.1f,.17f);
                if (radius<21 && ((dx<18 && dy>=-4) || (dy < -8 && dx<14))) c=Color.white;
                if (dx<14 && dy>=0 && dy<12) c=new Color(.04f,.33f,.47f);
                if (dx>35 && Mathf.Abs(dy)<dx*.65f &&
                    (Mathf.Abs(radius-45)<2.6f || Mathf.Abs(radius-57)<2.6f)) c=Cyan;
                tex.SetPixel(x,y,c);
            }
            tex.Apply(false,true);
            var sprite=Sprite.Create(tex,new Rect(0,0,128,128),new Vector2(.5f,.5f));
            sprite.hideFlags=HideFlags.HideAndDontSave;
            return sprite;
        }

        struct Signal
        {
            public ulong owner;
            public Vector3 pos;
            public float yaw;
            public string name;
        }
        sealed class Pin
        {
            public Signal signal;
            public GameObject marker;
            public RectTransform pointer;
            public Text caption;
        }

        static float Facing(PlayerMainController player)
        {
            var look=player.GetPlayerLookable();
            return (look ? look.transform : player.transform).eulerAngles.y;
        }

        void Update()
        {
            float now=Time.unscaledTime;
            if (now<nextTick) return;
            nextTick=now+.2f;
            var net=NetworkManager.Singleton;
            if (!net || !net.IsListening || net.CustomMessagingManager==null)
            {
                ResetSession();
                return;
            }
            if (messages!=net.CustomMessagingManager)
            {
                ResetSession();
                messages=net.CustomMessagingManager;
                if (!net.IsServer) messages.RegisterNamedMessageHandler(Channel, Receive);
            }
            var manager=Managers.GetManager<PlayersManager>();
            local=manager ? manager.GetActivePlayerController() : null;
            var loader=Managers.GetManager<PlanetLoader>();
            if (!local || !loader || !loader.GetCurrentPlanetData())
            {
                ClearPins();
                return;
            }
            if (net.IsServer)
            {
                signals.Clear();
                foreach (var p in manager.playersControllers)
                {
                    if (!p || !p.IsSpawned || !p.GetPlayerEquipment()) continue;
                    var inventory=p.GetPlayerEquipment().GetInventory();
                    if (inventory==null || !inventory.GetInsideWorldObjects().Any(w => w?.GetGroup()?.GetId()==Item)) continue;
                    string name=string.IsNullOrWhiteSpace(p.playerName) ? "Player " + p.OwnerClientId : p.playerName;
                    signals.Add(new Signal{ owner=p.OwnerClientId, pos=p.transform.position, yaw=Facing(p),
                        name=name.Substring(0,Math.Min(40,name.Length)).Replace('\n',' ').Replace('\r',' ') });
                }
                if (net.ConnectedClientsIds.Count>1) Broadcast(net,loader.GetCurrentPlanetData().GetPlanetHash());
            }
            else if (now-lastReceived>2f) signals.Clear();
            RefreshPins();
        }

        // Only the host reads equipment. Guests receive complete, expiring snapshots.
        void Broadcast(NetworkManager net,int planet)
        {
            using (var writer=new FastBufferWriter(16+signals.Count*128,Allocator.Temp))
            {
                writer.WriteValueSafe(planet);
                writer.WriteValueSafe(signals.Count);
                foreach (var s in signals)
                {
                    writer.WriteValueSafe(s.owner);
                    writer.WriteValueSafe(s.pos);
                    writer.WriteValueSafe(s.yaw);
                    writer.WriteValueSafe(s.name);
                }
                foreach (ulong id in net.ConnectedClientsIds)
                    if (id!=NetworkManager.ServerClientId)
                        messages.SendNamedMessage(Channel,id,writer,NetworkDelivery.ReliableSequenced);
            }
        }

        void Receive(ulong sender,FastBufferReader reader)
        {
            if (sender!=NetworkManager.ServerClientId) return;
            signals.Clear();
            reader.ReadValueSafe(out int planet);
            var loader=Managers.GetManager<PlanetLoader>();
            if (!loader || !loader.GetCurrentPlanetData() || loader.GetCurrentPlanetData().GetPlanetHash()!=planet) return;
            reader.ReadValueSafe(out int count);
            if (count<0 || count>64) return;
            for (int i=0;i<count;++i)
            {
                Signal s=new Signal();
                reader.ReadValueSafe(out s.owner);
                reader.ReadValueSafe(out s.pos);
                reader.ReadValueSafe(out s.yaw);
                reader.ReadValueSafe(out s.name);
                signals.Add(s);
            }
            lastReceived=Time.unscaledTime;
        }

        void RefreshPins()
        {
            var map=Managers.GetManager<MapDisplayerHandler>();
            foreach (var key in pins.Keys.Where(k=>!signals.Any(s=>s.owner==k)).ToArray())
            {
                if (pins[key].marker) Destroy(pins[key].marker);
                pins.Remove(key);
            }
            foreach (var s in signals)
            {
                if (!pins.TryGetValue(s.owner,out var pin)) pins.Add(s.owner,pin=new Pin());
                pin.signal=s;
                if (!map || !map.uiContainer || !map.mapMarkerGameObject || !icon) continue;
                if (!pin.marker)
                {
                    var go=pin.marker=Instantiate(map.mapMarkerGameObject,map.uiContainer.transform);
                    go.transform.localScale*=MapScale;
                    var marker=go.GetComponent<MapMarker>();
                    marker.SetIcon(icon,Cyan);
                    var image=marker.iconContainer.rectTransform;
                    // Rotate only the foreground. The map prefab and caption retain their orientation.
                    marker.iconContainer.enabled=false;
                    var arrow=new GameObject("Heading",typeof(RectTransform),typeof(Image));
                    arrow.layer=image.gameObject.layer;
                    var graphic=arrow.GetComponent<Image>();
                    graphic.sprite=icon;
                    graphic.raycastTarget=false;
                    var pointer=pin.pointer=graphic.rectTransform;
                    pointer.SetParent(image,false);
                    pointer.anchorMin=Vector2.zero;
                    pointer.anchorMax=Vector2.one;
                    pointer.sizeDelta=Vector2.zero;
                    pointer.anchoredPosition=Vector2.zero;
                    var title=new GameObject("Player name",typeof(RectTransform),typeof(Text),typeof(Outline));
                    title.layer=image.gameObject.layer;
                    title.transform.SetParent(image,false);
                    var text=pin.caption=title.GetComponent<Text>();
                    text.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                    text.fontSize=32;
                    text.alignment=TextAnchor.MiddleCenter;
                    text.supportRichText=false;
                    text.raycastTarget=false;
                    var rect=text.rectTransform;
                    float width=image.rect.width;
                    if (width<=0) width=32;
                    rect.sizeDelta=new Vector2(800,50);
                    rect.localScale=Vector3.one*(width/50f);
                    rect.anchoredPosition=Vector2.up*width;
                    go.SetActive(true);
                }
                pin.caption.text=s.name;
            }
        }

        void LateUpdate()
        {
            if (!local) return;
            foreach (var pin in pins.Values)
            {
                if (!pin.pointer || !pin.marker.activeInHierarchy) continue;
                var s=pin.signal;
                bool self=s.owner==local.OwnerClientId;
                var pos=self ? local.transform.position : s.pos;
                pin.marker.transform.position=new Vector3(pos.x,1500,pos.z);
                float degrees=self ? Facing(local) : s.yaw;
                var forward=Quaternion.Euler(0,degrees,0)*Vector3.forward;
                // Convert world heading into the actual map plane, including the prefab's tilt.
                var dir=pin.pointer.parent.InverseTransformVector(forward);
                // The original sprite's tip points down (-Y) at zero rotation.
                float angle=Mathf.Atan2(dir.x,-dir.y)*Mathf.Rad2Deg;
                pin.pointer.localRotation=Quaternion.Euler(0,0,angle);
            }
        }

        void OnGUI()
        {
            if (Event.current.type!=EventType.Repaint || !local || !icon || pins.Count==0 || MachineBeaconUpdater.HideBeacons) return;
            var windows=Managers.GetManager<WindowsHandler>();
            if (windows && windows.GetHasUiOpen()) return;
            var cam=Camera.main;
            if (!cam) return;
            if (label==null) label=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter,richText=false,fontStyle=FontStyle.Bold};
            float scale=Mathf.Clamp(Screen.height/1080f,.8f,2f);
            label.fontSize=Mathf.RoundToInt(16*scale);
            var origin=local.transform.position;
            foreach (var pin in pins.Values)
            {
                var s=pin.signal;
                if (s.owner==local.OwnerClientId) continue;
                var instances=ProceduralInstancesHandler.Instance;
                if (instances && instances.IsInsideAnInstance(origin,true)!=instances.IsInsideAnInstance(s.pos,true)) continue;
                var screen=cam.WorldToScreenPoint(s.pos+Vector3.up*2.4f);
                if (screen.z<=0 || screen.x<0 || screen.x>Screen.width) continue;
                float x=screen.x, y=Screen.height-screen.y;
                if (y<0 || y>Screen.height) continue;
                GUI.DrawTexture(new Rect(x-18*scale,y-36*scale,36*scale,36*scale),icon.texture);
                var r=new Rect(x-200*scale,y,400*scale,26*scale);
                string title=s.name+"  "+Mathf.RoundToInt(Vector3.Distance(origin,s.pos))+" m";
                label.normal.textColor=Color.black;
                GUI.Label(new Rect(r.x+1,r.y+2,r.width,r.height),title,label);
                label.normal.textColor=Color.white;
                GUI.Label(r,title,label);
            }
        }

        void ClearPins()
        {
            foreach (var pin in pins.Values) if (pin.marker) Destroy(pin.marker);
            pins.Clear();
            signals.Clear();
        }
        void ResetSession()
        {
            if (messages!=null) messages.UnregisterNamedMessageHandler(Channel);
            messages=null;
            local=null;
            ClearPins();
        }
        void OnDestroy()
        {
            ResetSession();
            harmony?.UnpatchSelf();
        }
    }
}
