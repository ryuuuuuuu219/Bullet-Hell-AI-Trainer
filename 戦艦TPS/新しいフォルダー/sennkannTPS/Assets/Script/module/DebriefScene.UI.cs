using System;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using TMPro;
using StellarSystem;

namespace Script
{
    public sealed partial class DebriefScene
    {
        TMP_FontAsset font;
        TextMeshProUGUI header,status;
        Button returnButton,retryButton;
        RectTransform content;
        public string HeaderText=>header.text;
        public int DisplayedDropCount=>content.childCount;
        static string Known(string value)=>string.IsNullOrWhiteSpace(value)?"未設定":value;
        public static string FormatHeader(CampaignDebriefSnapshot data)
        {
            var b=data.battle;var c=data.cumulative;
            string label="撤退",flavor;
            if(b.outcome==BattleOutcome.Victory){label="勝利";flavor="該当宙域を制圧した！このまま進軍する";}
            else if(b.reason=="沈没"){label="沈没";flavor="沈没され救助された……";}
            else if(b.reason=="無力化")flavor="攻撃手段を失ったため帰還した……";
            else if(b.reason=="護衛対象全滅")flavor="作戦に失敗し帰還した……";
            else flavor="戦略的撤退で帰還した……";
            return "出撃結果："+label+"\n"+flavor+"\n\n\n出撃先コード："+Known(data.destinationStageId)+
                "\n敵勢力・部隊："+Known(data.destinationFactionName)+"\n交戦部隊コード："+Known(b.stageId)+
                "\n交戦勢力："+Known(b.factionName)+"\n\n航行距離："+c.DistanceText+"AU\n撃破数："+c.Destroyed+
                "\n撤退数："+c.Retreated+"\n無力化数："+c.Neutralized;
        }
        RectTransform Rect(string name,Transform parent)
        {
            var r=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();r.SetParent(parent,false);return r;
        }
        static void Stretch(RectTransform r,Vector2 min,Vector2 max,Vector2 insetMin,Vector2 insetMax)
        {r.anchorMin=min;r.anchorMax=max;r.offsetMin=insetMin;r.offsetMax=insetMax;}
        TextMeshProUGUI Text(string name,Transform parent,string value,float size)
        {
            var t=Rect(name,parent).gameObject.AddComponent<TextMeshProUGUI>();t.font=font;t.fontSize=size;
            t.text=value;t.color=new Color(.9f,.94f,1);t.richText=false;t.raycastTarget=false;
            return t;
        }
        Button Button(string name,Transform parent,string label,Action action)
        {
            var r=Rect(name,parent);var image=r.gameObject.AddComponent<Image>();image.color=new Color(.12f,.25f,.37f);
            var button=r.gameObject.AddComponent<Button>();button.targetGraphic=image;button.onClick.AddListener(()=>action());
            var t=Text("Label",r,label,24);t.alignment=TextAlignmentOptions.Center;
            Stretch(t.rectTransform,Vector2.zero,Vector2.one,Vector2.zero,Vector2.zero);return button;
        }
        void BuildView()
        {
            var installed=Font.GetOSInstalledFontNames();
            foreach(var family in new[]{"Yu Gothic","Meiryo","Noto Sans CJK JP","Arial"})
                if(installed.Contains(family)){font=TMP_FontAsset.CreateFontAsset(family,"Regular");if(font!=null)break;}
            if(font==null)font=TMP_Settings.defaultFontAsset;
            if(font==null)throw new InvalidOperationException("表示用フォントが見つかりません。");
            var canvas=Rect("Debrief Canvas",transform).gameObject.AddComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;
            canvas.gameObject.AddComponent<GraphicRaycaster>();
            var scaler=canvas.gameObject.AddComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution=new Vector2(1280,900);scaler.matchWidthOrHeight=.5f;
            var panel=Rect("Panel",canvas.transform);Stretch(panel,Vector2.zero,Vector2.one,Vector2.zero,Vector2.zero);
            panel.gameObject.AddComponent<Image>().color=new Color(.025f,.045f,.07f);
            header=Text("Result",panel,"結果を反映しています…",20);header.lineSpacing=-4;
            Stretch(header.rectTransform,new Vector2(0,1),Vector2.one,new Vector2(36,-435),new Vector2(-36,-24));
            var label=Text("Drop heading",panel,"ドロップ",26);
            Stretch(label.rectTransform,new Vector2(0,1),Vector2.one,new Vector2(36,-480),new Vector2(-36,-440));
            var scroll=Rect("Drops",panel);Stretch(scroll,Vector2.zero,Vector2.one,new Vector2(36,130),new Vector2(-36,-486));
            scroll.gameObject.AddComponent<Image>().color=new Color(.045f,.075f,.11f);
            var view=Rect("Viewport",scroll);Stretch(view,Vector2.zero,Vector2.one,Vector2.zero,Vector2.zero);
            view.gameObject.AddComponent<RectMask2D>();
            content=Rect("Content",view);content.anchorMin=new Vector2(0,1);content.anchorMax=Vector2.one;
            content.pivot=new Vector2(.5f,1);content.sizeDelta=Vector2.zero;
            var layout=content.gameObject.AddComponent<VerticalLayoutGroup>();layout.padding=new RectOffset(18,18,12,12);
            layout.spacing=12;layout.childControlHeight=true;layout.childControlWidth=true;layout.childForceExpandHeight=false;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit=ContentSizeFitter.FitMode.PreferredSize;
            var sr=scroll.gameObject.AddComponent<ScrollRect>();sr.viewport=view;sr.content=content;sr.horizontal=false;
            sr.movementType=ScrollRect.MovementType.Clamped;sr.scrollSensitivity=40;
            var bar=Rect("Scrollbar",scroll);Stretch(bar,new Vector2(1,0),Vector2.one,new Vector2(-12,4),new Vector2(-2,-4));
            bar.gameObject.AddComponent<Image>().color=new Color(.08f,.14f,.2f);
            var handle=Rect("Handle",bar);handle.sizeDelta=Vector2.zero;var handleImage=handle.gameObject.AddComponent<Image>();handleImage.color=new Color(.3f,.55f,.7f);
            var scrollbar=bar.gameObject.AddComponent<Scrollbar>();scrollbar.handleRect=handle;scrollbar.targetGraphic=handleImage;
            scrollbar.direction=Scrollbar.Direction.BottomToTop;sr.verticalScrollbar=scrollbar;
            status=Text("Status",panel,"",18);
            Stretch(status.rectTransform,Vector2.zero,new Vector2(1,0),new Vector2(36,72),new Vector2(-36,125));
            retryButton=Button("Retry",panel,"結果反映を再試行",Retry);
            Stretch((RectTransform)retryButton.transform,Vector2.zero,Vector2.zero,new Vector2(36,18),new Vector2(310,66));
            returnButton=Button("Back",panel,"戻る",Back);
            Stretch((RectTransform)returnButton.transform,new Vector2(1,0),new Vector2(1,0),new Vector2(-236,18),new Vector2(-36,66));
            var events=new GameObject("Debrief input",typeof(EventSystem),typeof(InputSystemUIInputModule));events.transform.SetParent(transform);
        }
        void RefreshStatus(){status.text=Error??"";retryButton.gameObject.SetActive(Error!=null);returnButton.interactable=Ready;}
        void PopulateView(CampaignDebriefSnapshot data)
        {
            header.text=FormatHeader(data);
            foreach(Transform child in content){child.gameObject.SetActive(false);Destroy(child.gameObject);}
            foreach(var item in data.cumulative.DisplayDrops())
            {
                var row=Rect("Drop",content);
                var layout=row.gameObject.AddComponent<VerticalLayoutGroup>();layout.spacing=4;layout.childControlHeight=true;
                layout.childControlWidth=true;layout.childForceExpandHeight=false;
                Text("Name",row,"（"+new[]{"兵装","設備","戦術"}[(int)item.kind]+"）"+RewardCatalog.Name(item),24);
                var performance=Text("Performance",row,PerformanceLines(item),20);performance.textWrappingMode=TextWrappingModes.NoWrap;
                Text("Description",row,item.kind==OwnedItemKind.Tactics?TacticPresentation.Descriptions[item.catalogId]:item.kind==OwnedItemKind.Equipment?EquipmentDescriptions[item.family]:WeaponDescription(item),18);
            }
            Canvas.ForceUpdateCanvases();LayoutRebuilder.ForceRebuildLayoutImmediate(content);
        }
        static string WeaponDescription(OwnedItem item)
        {
            // Descriptions from WeaponCatalog.csv; numerical catalogue migration remains separate.
            var w=MvpWeaponCatalog.Entries.Single(v=>(int)v.Family==item.family&&v.CatalogId==item.catalogId);
            return w.IsCollisionBody?"衝突体を構成するハル。":"初期兵装。";
        }
        static readonly string[] EquipmentDescriptions={
            "散布界を補正する設備。","装填速度を補正する設備。","艦載機数の上限と発艦間隔を設定する設備。",
            "命中を補正する設備。","非実弾兵器を屈折させ、ダメージを軽減する設備。","旋回性能を設定する設備。",
            "速度性能を設定する設備。","速力と旋回性能を補正する設備。","熱量の蓄積加算量を軽減する設備。",
            "EMの蓄積加算量を軽減する設備。","熱量の蓄積値上限を補正する設備。","EMの蓄積値上限を補正する設備。"};
        static readonly Dictionary<string,string> FieldNames=new Dictionary<string,string>{
            {"spreadCorrection","散布界補正"},{"reloadCorrection","装填時間補正"},{"aircraftCapacity","艦載機搭載数"},
            {"launchInterval","発艦間隔"},{"hitCorrection","命中補正"},{"refraction","屈折率"},{"damageReduction","損傷軽減率"},
            {"turnSpeed","旋回速度"},{"speed","速度"},{"speedMultiplier","速度倍率"},{"turnMultiplier","旋回倍率"},
            {"heatCorrection","熱補正"},{"emCorrection","電磁補正"},{"heatCapOffset","熱上限補正"},{"emCapOffset","電磁上限補正"}};
        public static string PerformanceLines(OwnedItem item)
        {
            if(item.kind==OwnedItemKind.Weapon)
            {
                var w=MvpWeaponCatalog.Entries.Single(v=>(int)v.Family==item.family&&v.CatalogId==item.catalogId);
                return FormattableString.Invariant($"威力：{w.Power}\n貫通力：{w.Penetration}\n弾速：{w.Speed}U/s\n射程：{w.Range}U\n装填時間：{w.ReloadSeconds}秒\n熱：{w.Heat}\n電磁：{w.Em}\nコア倍率：{w.CoreMultiplier}\n艦速補正：{w.ShipSpeedCorrectionPercent}%");
            }
            return string.Join("\n",item.performance.Select(p=>(FieldNames.TryGetValue(p.key,out var label)?label:p.key)+"："+
                (p.key=="陣形"?TacticPresentation.Formations[(int)p.Number]:p.value)));
        }
        void OnDestroy(){if(font!=null && font!=TMP_Settings.defaultFontAsset)Destroy(font);}
    }
}
