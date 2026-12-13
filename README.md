# 精准选择 · PDFX-PreciseSelect

PDF-XChange Editor x64 的原生批注选择工具，适合在密集的工程图中框选测量线和短批注。外围周长折线即使包围整片选区，只要实际路径没有经过选区，就不会因外接矩形重叠而被选中。

[下载最新版本](https://github.com/weixi11/PDFX-PreciseSelect/releases/latest) · [测试记录](VALIDATION.md)

## 使用

单击顶部快速访问工具栏中的「精准选择」。即使没有安装其它插件，也能独立使用。

| 手势 | 效果 |
| --- | --- |
| 从左向右拖动 | 完整框选。线的所有顶点都要在框内 |
| 从右向左拖动 | 相交框选。实际路径进入选区或接触边界即可 |
| 单击 | 选择点击位置附近最近的线，距离相同优先上层 |
| Ctrl 加单击或拖动 | 逐项切换选中状态 |
| 单击空白 | 清空批注选区 |
| 拖动过程中按 Esc 或右键 | 放弃本次框选，保留原选区 |
| 松开鼠标后按回车、Esc、右键或再次点击工具按钮 | 保留选区，切回编辑器的注释编辑工具 |

例如，两条 U 形的周长测量线围着三条独立小短线。可以从左向右框住三条短线，也可以从右向左拖一个窄框穿过三条短线。按回车后即可对选中的批注使用原生编辑命令。

精准选择只更改选区，不会分割或保存 PDF。程序在编辑器内运行，无需常驻辅助程序或网络服务。

## 范围和限制

- 注意拖动的水平方向。直线、距离、折线、周长、多边形、面积和墨迹按线段或顶点判断。多笔墨迹按原来的笔画分别计算，框选的结果仍为整个批注。
- 矩形和椭圆按轮廓判断。闭合图形内部留空，填充不参与判断。框选以路径为准，线宽、箭头和测量文字不计入路径。单击增加线宽和屏幕容差。
- 便签、文本框、图章、声音和附件按批注范围判断。高亮等文字标记按各文字四边形的矩形范围判断。
- 跳过隐藏批注、带独立旋转属性的矩形和椭圆、链接、表单与不支持的类型。锁定和只读权限仍由编辑器执行。无法选择底图内容或把同一条折线的一个局部当成独立批注。

## 安装

1. 保存文件，关闭编辑器。下载 Releases 中的 ZIP 和对应的 SHA-256 校验值。
2. 把 ZIP 解压到编辑器安装目录的 `Plugins.x64`，保留子目录。
3. 正常打开编辑器，点击「精准选择」。原有「选择注释」仍然可用。

```text
Plugins.x64/
├── PreciseSelect.pvp
├── PreciseSelect.Core.dll
└── PreciseSelect/Interop/PreciseSelect.Interop.dll
```

升级时请先备份三个文件。卸载时关闭编辑器后移走三个文件。日志位于便携版的 `Data/PreciseSelect` 或当前用户的本地应用数据目录。

## 构建与测试

Windows x64，.NET Framework 4.x 编译工具，PDF-XChange Editor x64 本地安装。构建从编辑器的类型库生成独立接口程序集。

```powershell
$editor = 'C:\Path\To\PDF Editor'
.\build.ps1 -EditorDirectory $editor -Tests
.\package.ps1 -EditorDirectory $editor
.\install.ps1 -EditorDirectory $editor
```

构建结果写入 `dist`，压缩包写入 `release`。安装脚本只安装上述三个文件，并备份已有同名文件。

宿主测试需要 Python 和 pypdf 7 来生成合成测试文档。将独立编辑器副本放入 `obj/host`，确保程序位于 `obj/host/PXCEditor.exe`，退出其它编辑器后运行 `powershell.exe -NoProfile -File tests/Smoke.ps1`。测试构建仅供独立副本使用。
