# Read annotated addresses and their containing functions from Ghidra.
# @runtime PyGhidra

"""Read annotated addresses and their containing functions from Ghidra."""

import argparse

import jpype


def parse_args(args, standalone=False):
    parser = argparse.ArgumentParser(description=__doc__)
    if standalone:
        parser.add_argument("--program", default="wagan.wa")
    parser.add_argument("addresses", nargs="+", type=lambda text: int(text, 16))
    parser.add_argument("--disassembly", action="store_true")
    return parser.parse_args(args)


def inspect(program, options):
    from ghidra.app.decompiler import DecompInterface
    from ghidra.program.model.listing import CommentType
    from ghidra.util.task import TaskMonitor

    address_space = program.getAddressFactory().getDefaultAddressSpace()
    listing = program.getListing()
    references = program.getReferenceManager()
    decompiler = DecompInterface()
    try:
        if not options.disassembly and not decompiler.openProgram(program):
            raise RuntimeError(str(decompiler.getLastMessage()))
        for offset in options.addresses:
            address = address_space.getAddress(offset)
            function = program.getFunctionManager().getFunctionContaining(address)
            print(f"\n{program.getName()} @ {address}")
            if function is not None:
                entry = function.getEntryPoint()
                print(f"{function.getName()} @ {entry}")
            else:
                entry = address
            for location in dict.fromkeys((address, entry)):
                for kind in CommentType.values():
                    comment = listing.getComment(kind, location)
                    if comment:
                        print(f"{location} {kind}: {comment}")
                for reference in references.getReferencesTo(location):
                    print(f"{reference.getFromAddress()} -> {location} [{reference.getReferenceType()}]")
            for reference in references.getReferencesFrom(address):
                print(f"{address} -> {reference.getToAddress()} [{reference.getReferenceType()}]")
            if options.disassembly:
                if function is None:
                    instruction = listing.getInstructionContaining(address)
                    if instruction is not None:
                        print(f"{instruction.getAddress()} {instruction}")
                else:
                    for instruction in listing.getInstructions(function.getBody(), True):
                        print(f"{instruction.getAddress()} {instruction}")
            elif function is not None:
                result = decompiler.decompileFunction(function, 30, TaskMonitor.DUMMY)
                if result.decompileCompleted():
                    print(result.getDecompiledFunction().getC())
                else:
                    print(f"Decompilation failed: {result.getErrorMessage()}")
    finally:
        decompiler.dispose()


if __name__ == "__main__":
    if jpype.isJVMStarted():
        # PyGhidra's script host supplies the program and script arguments.
        inspect(currentProgram, parse_args([str(argument) for argument in getScriptArgs()]))  # noqa: F821
    else:
        from read_only_project import open_project, read_only_program

        options = parse_args(None, standalone=True)
        with open_project() as project, read_only_program(project, options.program) as program:
            inspect(program, options)
