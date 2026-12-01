// Apply or verify the local Wagang research notes in a Ghidra program.
//@category Wagang

import ghidra.app.script.GhidraScript;
import ghidra.program.model.address.Address;
import ghidra.program.model.listing.CommentType;
import ghidra.program.model.listing.Function;
import ghidra.program.model.symbol.SourceType;
import ghidra.program.model.symbol.Symbol;
import java.nio.file.Files;
import java.nio.file.Path;
import java.util.HashSet;
import java.util.List;

public class WagangResearch extends GhidraScript {
    private static final String START = "[Wagang research]\n";
    private static final String END = "\n[/Wagang research]";

    @Override
    public void run() throws Exception {
        String[] args = getScriptArgs();
        String mode = args[0];
        Path root = Path.of(args[1]);
        Path report = Path.of(args[2]);
        var programs = Files.readAllLines(root.resolve("programs.tsv"));
        if (mode.equals("inventory")) {
            var present = new java.util.ArrayList<String>();
            for (String row : programs.subList(1, programs.size())) {
                String name = row.split("\t")[0];
                if (state.getProject().getProjectData().getFile("/" + name) != null) {
                    present.add(name);
                }
            }
            Files.write(report, present);
            return;
        }
        boolean apply = mode.equals("apply");
        if (!apply && !mode.equals("verify")) throw new IllegalArgumentException(mode);
        String program = currentProgram.getName();
        String digest = currentProgram.getExecutableSHA256();
        if (!programs.contains(program + "\t" + digest.toLowerCase(java.util.Locale.ROOT))) {
            throw new IllegalStateException("Unexpected executable: " + program + " " + digest);
        }
        var seen = new HashSet<Address>();
        try (var paths = Files.list(root.resolve("annotations"))) {
            for (Path file : paths.filter(p -> p.toString().endsWith(".tsv")).sorted().toList()) {
                List<String> rows = Files.readAllLines(file);
                for (String row : rows.subList(1, rows.size())) {
                    String[] fields = row.split("\t", -1);
                    if (!fields[0].equals(program)) continue;
                    Address address = toAddr(Long.decode(fields[1]));
                    if (!seen.add(address) || !currentProgram.getMemory().contains(address)) {
                        throw new IllegalStateException("Duplicate or unmapped address: " + address);
                    }
                    applyRow(address, fields, apply);
                }
            }
        } catch (Exception error) {
            if (apply) currentProgram.setTemporary(true);
            throw error;
        }
        if (seen.isEmpty()) throw new IllegalStateException("No annotations for " + program);
        if (apply && program.equals("wagan.wa")) {
            var entries = new java.util.ArrayList<String>();
            for (Function function : currentProgram.getFunctionManager().getFunctions(true)) {
                entries.add(Long.toHexString(function.getEntryPoint().getOffset()));
            }
            Files.write(root.resolve(".work/wagan-function-starts.txt"), entries);
        }
        String summary = mode + "\t" + program + "\t" + digest + "\t" + seen.size();
        Files.writeString(report, summary + "\n");
        println(summary);
    }

    private void applyRow(Address address, String[] fields, boolean apply) throws Exception {
        String kind = fields[2];
        String name = fields[3];
        if (kind.equals("function")) {
            Function function = getFunctionAt(address);
            if (function == null && apply && getFunctionContaining(address) == null) {
                if (getInstructionAt(address) == null) disassemble(address);
                function = createFunction(address, name);
            }
            if (function == null) throw new IllegalStateException("Check function boundary: " + address);
            if (!name.equals(function.getName()) && apply &&
                    function.getSymbol().getSource() != SourceType.USER_DEFINED) {
                function.setName(name, SourceType.USER_DEFINED);
            }
            if (!name.equals(function.getName())) throw new IllegalStateException("Function name: " + address);
        } else if (kind.equals("label")) {
            var symbols = currentProgram.getSymbolTable();
            Symbol label = symbols.getGlobalSymbol(name, address);
            if (label == null && apply) {
                label = createLabel(address, name, true, SourceType.USER_DEFINED);
            }
            if (label == null) throw new IllegalStateException("Missing label: " + address);
        } else if (kind.equals("comment")) {
            var instruction = getInstructionContaining(address);
            if (instruction != null && !address.equals(instruction.getMinAddress())) {
                throw new IllegalArgumentException("Comment inside instruction: " + address);
            }
        } else {
            throw new IllegalArgumentException(kind);
        }
        String block = START + fields[4] + "\n" + fields[5] + END;
        var listing = currentProgram.getListing();
        String prior = listing.getComment(CommentType.PRE, address);
        if (prior != null && prior.contains(block)) return;
        if (!apply) throw new IllegalStateException("Missing or changed comment: " + address);
        String updated = block;
        if (prior != null && !prior.isEmpty()) {
            int start = prior.indexOf(START);
            int end = prior.indexOf(END);
            if (start < 0 && end < 0) updated = prior + "\n" + block;
            else if (start >= 0 && end > start) updated = prior.substring(0, start) + block + prior.substring(end + END.length());
            else throw new IllegalStateException("Incomplete research comment: " + address);
        }
        listing.setComment(address, CommentType.PRE, updated);
    }
}
