# 项目开发约定

- 提交信息使用英文约定式提交，并带 scope，例如 `docs(campaign): clarify victory rewards`。
- 日常开发按改动范围做最小验证。纯文档或注释改动只检查差异。行为改动优先跑能覆盖改动的单项检查或最小测试组。只有影响无法通过定点检查覆盖，或用户明确要求时，才跑全量回归。参见[验证入口](docs/implementation.md#验证入口)。
- 逆向原版时优先查现有 Ghidra 数据库，按[定向逆向流程](analysis/ghidra/README.md#定向逆向流程)核查会影响重制的行为。
- 使用 [Mecha Ghidra MCP](analysis/ghidra/README.md#mcp-批量保存) 时，纯查询不主动保存。直接修改数据库时，用 `db.write()` 分批提交相关修改，专题结束后仅对有改动的程序各调用一次 `db.save()`。
- 开发或对照原版时，如发现可能导致奖励漏算、剧情旗标漏写或切场跳过事件的缺陷，主动向用户报告，并记入[实现进度与待办](docs/implementation.md)。
