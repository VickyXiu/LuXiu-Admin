# 自定义 SVG

把 SVG 文件直接放入本目录，开发时由 Vite 自动扫描，发布时重新构建前端。文件名不含扩展名的部分即图标名，例如 company.svg 对应 `custom:company`。文件名可使用文字、数字、下划线、短横线和点，区分大小写。

使用带有效 viewBox 或数字宽高的纯矢量 SVG，支持 g、path、rect、circle、ellipse、line、polyline、polygon 和基础填色、描边、变换属性。建议用 currentColor 跟随主题。

请将文字转为路径，移除样式表、内联 style、脚本、事件、图片、外部引用、渐变及其他非基础结构。含不支持结构的文件将被跳过。
