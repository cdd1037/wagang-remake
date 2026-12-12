"""Export potential gaps in the saved Ghidra function listing without modifying it."""

import json
import re
import struct
from collections import Counter, defaultdict
from functools import lru_cache
from pathlib import Path

import pyghidra

ROOT = Path(__file__).resolve().parents[1]


def hx(value):
    return f"{value:08x}"


def scan(program):
    from jpype import JByte

    address = program.getAddressFactory().getDefaultAddressSpace().getAddress

    def read_bytes(start, size):
        buf = JByte[size]
        if memory.getBytes(address(start), buf) != size:
            raise ValueError(f"Short read at {hx(start)}")
        return bytes(buf)

    memory = program.getMemory()
    listing = program.getListing()
    manager = program.getFunctionManager()
    refs = program.getReferenceManager()
    segments = [
        (str(b.getName()), b.getStart().getOffset(), b.getEnd().getOffset(), b.isExecute())
        for b in memory.getBlocks()
        if b.isInitialized() and b.getStart().getOffset() < 0x80000000
    ]
    executable = [(name, start, end) for name, start, end, x in segments if x]

    def is_exec(value):
        return any(start <= value <= end for _, start, end in executable)

    funcs = {f.getEntryPoint().getOffset(): str(f.getName()) for f in manager.getFunctions(True)}

    @lru_cache(None)
    def classify(value):
        if value in funcs:
            return ("entry", f"{hx(value)} {funcs[value]}")
        addr = address(value)
        i = listing.getInstructionContaining(addr)
        f = manager.getFunctionContaining(addr)
        owner = f"{f.getEntryPoint()} {f.getName()}" if f else None
        if i is not None:
            return ("interior" if i.getAddress() != addr else ("body" if f else "orphan"), owner)
        d = listing.getDefinedDataContaining(addr)
        return ("data" if d else "undefined", owner)

    raw_counts = Counter()
    decoded_counts = Counter()
    decoded_candidates = defaultdict(list)
    raw_uncovered = defaultdict(list)
    source_counts = Counter()
    prologues = set()
    leaders = set()
    blocks = {}
    prev = None
    for i in listing.getInstructions(True):
        a = i.getAddress().getOffset()
        if not is_exec(a):
            continue
        ftype = i.getFlowType()
        if not (prev and prev.getFallThrough() == i.getAddress()) and classify(a)[0] == "orphan":
            leaders.add(a)
        prev = i
        if ftype.isComputed() or not (ftype.isCall() or ftype.isJump()):
            continue
        kind = "call" if ftype.isCall() else ("conditional" if ftype.isConditional() else "jump")
        for flow in i.getFlows():
            target = flow.getOffset()
            if not is_exec(target):
                continue
            typ, _ = classify(target)
            decoded_counts[kind, typ] += 1
            if typ != "entry":
                decoded_candidates[target].append((a, kind))

    # Raw opcode matches include instruction interiors and data. Check the listing separately.
    for name, start, end in executable:
        blob = read_bytes(start, end - start + 1)
        blocks[name] = {"start": hx(start), "end": hx(end), "nonzero_bytes": len(blob) - blob.count(0)}
        for match in re.finditer(rb"[\xe8\xe9]", blob[:-4]):
            index = match.start()
            a = start + index
            op = f"{blob[index]:02x}"
            raw_counts[op, "any"] += 1
            target = (a + 5 + struct.unpack_from("<i", blob, index + 1)[0]) & 0xFFFFFFFF
            if not is_exec(target):
                continue
            source_type, _ = classify(a)
            target_type, _ = classify(target)
            if source_type in ("entry", "body", "orphan"):
                inst = listing.getInstructionAt(address(a))
                if inst is not None and inst.getLength() == 5:
                    kind = inst.getFlowType()
                    if (op == "e8" and kind.isCall()) or (op == "e9" and kind.isJump()):
                        source_type = "decoded"
            source_counts[op, source_type, target_type] += 1
            raw_counts[op, "exec_target"] += 1
            if source_type == "undefined":
                raw_uncovered[target].append((a, op))
        for match in re.finditer(rb"\x55(?:\x8b\xec|\x89\xe5)", blob):
            addr = start + match.start()
            if classify(addr)[0] in ("orphan", "undefined", "data"):
                prologues.add(addr)
    candidate_addrs = prologues | leaders | {t for t in decoded_candidates if classify(t)[0] != "body"}
    pointers = defaultdict(list)
    if candidate_addrs:
        for name, start, end, _ in segments:
            blob = read_bytes(start, end - start + 1)
            for index in range(len(blob) - 3):
                ptr = struct.unpack_from("<I", blob, index)[0]
                if ptr in candidate_addrs:
                    pointers[ptr].append(start + index)

    def describe(a):
        typ, owner = classify(a)
        addr = address(a)
        b = memory.getBlock(addr)
        begin = max(b.getStart().getOffset(), a - 8)
        end = min(b.getEnd().getOffset() + 1, a + 20)
        i = listing.getInstructionAt(addr)
        return {
            "kind": typ,
            "owner": owner,
            "block": str(b.getName()),
            "bytes": read_bytes(begin, end - begin).hex(" "),
            "prefix_length": a - begin,
            "inst": str(i) if i else None,
            "symbol": str(program.getSymbolTable().getPrimarySymbol(addr))
            if program.getSymbolTable().getPrimarySymbol(addr)
            else None,
            "refs": [
                (str(ref.getFromAddress()), str(ref.getReferenceType()))
                for ref in refs.getReferencesTo(addr)
            ],
            "pointers": [hx(p) for p in pointers[a]],
        }

    return {
        "program": str(program.getName()),
        "function_entries": len(funcs),
        "blocks": blocks,
        "raw_counts": {f"{op}:{label}": count for (op, label), count in sorted(raw_counts.items())},
        "raw_breakdown": {
            f"{op}:{src}:{dst}": count for (op, src, dst), count in sorted(source_counts.items())
        },
        "decoded_counts": {
            f"{kind}:{typ}": count for (kind, typ), count in sorted(decoded_counts.items())
        },
        "decoded_call_target_counts": dict(
            Counter(
                classify(t)[0]
                for t, sites in decoded_candidates.items()
                if any(k == "call" for _, k in sites)
            )
        ),
        "decoded_call_candidates": {
            hx(t): {**describe(t), "sites": [(hx(a), k, classify(a)[1]) for a, k in sites]}
            for t, sites in sorted(decoded_candidates.items())
            if any(k == "call" for _, k in sites)
        },
        "nonbody_jump_targets": {
            hx(t): {**describe(t), "sites": [(hx(a), k, classify(a)[1]) for a, k in sites]}
            for t, sites in sorted(decoded_candidates.items())
            if classify(t)[0] != "body" and all(k != "call" for _, k in sites)
        },
        "prologues": {hx(t): describe(t) for t in sorted(prologues)},
        "orphan_leaders": {hx(t): describe(t) for t in sorted(leaders)},
        "raw_uncovered": {
            hx(t): {"kind": classify(t)[0], "sites": [(hx(a), k) for a, k in sites]}
            for t, sites in sorted(raw_uncovered.items())
        },
    }


def main():
    output = ROOT / ".work" / "function-gap-audit"
    output.mkdir(parents=True, exist_ok=True)
    pyghidra.start()
    project = pyghidra.open_project(ROOT / "project", "Wagang")
    try:
        for row in (ROOT / "programs.tsv").read_text(encoding="utf-8").splitlines()[1:]:
            name = row.split("\t")[0]
            with pyghidra.program_context(project, "/" + name) as program:
                data = scan(program)
            (output / f"{name}.json").write_text(json.dumps(data, indent=2), encoding="utf-8")
            counts = data["raw_breakdown"]
            calls = sum(n for key, n in counts.items() if key.startswith("e8:decoded:"))
            print(
                f"{name}: {calls} direct calls, {calls - counts.get('e8:decoded:entry', 0)} without function entries"
            )
    finally:
        project.close()


if __name__ == "__main__":
    main()
