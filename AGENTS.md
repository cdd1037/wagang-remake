# 项目开发约定

- 提交信息使用英文约定式提交，并带 scope，例如 `docs(campaign): clarify victory rewards`。
- 逆向原版时优先查现有 Ghidra 数据库，按[定向逆向流程](analysis/ghidra/README.md#定向逆向流程)核查会影响重制的行为。
- 开发或对照原版时，如发现可能导致奖励漏算、剧情旗标漏写或切场跳过事件的缺陷，主动向用户报告，并记入[实现进度与待办](docs/implementation.md)。
