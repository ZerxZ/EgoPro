namespace EgoPro.Backend;

/// <summary>启动器、关于面板和离线发行说明共用的源代码授权范围。</summary>
public static class ProjectLicense
{
    public const string Id = "AGPL-3.0-or-later";
    public const string Source = "https://github.com/ZerxZ/EgoPro";
    public const string Attribution = "本项目受《游戏王》系列启发。漫画原作为高桥和希，相关权利归高桥和希 / Studio Dice、集英社、KONAMI 等权利人所有。";
    public const string Independent = "本项目与原作者、原版权方及关联公司无任何官方关联、背书或授权关系。";
    public const string Terms = "EgoPro 自有源码及随附说明采用 " + Id + "。许可证全文见 COPYING，第三方组件各自保留原许可。";
    public const string Assets = "源码许可不授予第三方素材的使用或分发权。请单独核对外部项目、Mod、卡库、图片和音频的授权。";
    public const string Notice = Attribution + "\n" + Independent + "\n" + Terms + "\n" + Assets + "\n" + Source;
}
