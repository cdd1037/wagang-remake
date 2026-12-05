// Export a read-only census of the functions in the saved research project.
//@category Wagang

import ghidra.app.script.GhidraScript;
import ghidra.program.model.address.Address;
import ghidra.program.model.listing.Function;
import java.io.BufferedWriter;
import java.nio.file.Files;
import java.nio.file.Path;
import java.util.ArrayList;
import java.util.Arrays;
import java.util.HashMap;
import java.util.HashSet;
import java.util.List;
import java.util.Map;
import java.util.Set;
import java.util.TreeSet;

public class WagangCoverage extends GhidraScript {
    private record FunctionEvidence(Set<String> subjects, boolean entryAnnotation) {}

    @Override
    public void run() throws Exception {
        String[] args = getScriptArgs();
        Path root = Path.of(args[0]);
        Path output = Path.of(args[1]);
        String program = currentProgram.getName();
        Files.createDirectories(output);
        var annotated = new HashMap<Address, FunctionEvidence>();
        var upstream = new HashMap<Address, Integer>();
        var detached = new ArrayList<String>();

        try (var tables = Files.list(root.resolve("annotations"))) {
            for (Path table : tables.filter(p -> p.toString().endsWith(".tsv")).sorted().toList()) {
                List<String> lines = Files.readAllLines(table);
                String subject = table.getFileName().toString().replace(".tsv", "");
                for (String line : lines.subList(1, lines.size())) {
                    String[] fields = line.split("\t", 4);
                    if (!program.equals(fields[0])) continue;
                    Address address = toAddr(Long.decode(fields[1]));
                    Function owner = getFunctionContaining(address);
                    if (owner == null) {
                        detached.add(address + "\tannotation\t" + subject);
                        continue;
                    }
                    Address entry = owner.getEntryPoint();
                    boolean atEntry = entry.equals(address);
                    FunctionEvidence evidence = annotated.computeIfAbsent(entry,
                        key -> new FunctionEvidence(new TreeSet<>(), false));
                    evidence.subjects().add(subject);
                    if (atEntry && !evidence.entryAnnotation()) {
                        annotated.put(entry, new FunctionEvidence(evidence.subjects(), true));
                    }
                }
            }
        }
        List<String> bookmarks = Files.readAllLines(root.resolve("upstream-bookmarks.tsv"));
        for (String row : bookmarks.subList(1, bookmarks.size())) {
            String[] fields = row.split("\t", 3);
            if (!program.equals(fields[0])) continue;
            Address address = toAddr(Long.decode(fields[1]));
            Function owner = getFunctionContaining(address);
            if (owner == null) detached.add(address + "\tupstream\t");
            else upstream.merge(owner.getEntryPoint(), 1, Integer::sum);
        }

        Set<Address> entryPoints = new HashSet<>();
        var externalEntries = currentProgram.getSymbolTable().getExternalEntryPointIterator();
        while (externalEntries.hasNext()) entryPoints.add(externalEntries.next());

        try (var out = Files.newBufferedWriter(output.resolve(program + "-functions.tsv"))) {
            out.write("entry\tname\tblock\tbody_bytes\tanalysis\tentry_point\tannotation\tsubjects\tupstream_addresses\tflow_caller_entries\tother_reference_sites\n");
            for (Function function : currentProgram.getFunctionManager().getFunctions(true)) {
                monitor.checkCancelled();
                writeFunction(out, function, annotated, upstream, entryPoints);
            }
        }
        detached.sort(null);
        detached.addFirst("address\tevidence\tsubject");
        Files.write(output.resolve(program + "-detached-evidence.tsv"), detached);
    }

    private void writeFunction(BufferedWriter out, Function function,
            Map<Address, FunctionEvidence> annotated, Map<Address, Integer> upstream,
            Set<Address> entryPoints) throws Exception {
        Address entry = function.getEntryPoint();
        boolean library = Arrays.stream(currentProgram.getBookmarkManager().getBookmarks(entry))
            .anyMatch(bookmark -> bookmark.getCategory().equals("Function ID Analyzer")
                && bookmark.getComment().contains("Library Function"));
        String analysis = function.isThunk() ? "thunk" : library ? "library" : "candidate";
        FunctionEvidence evidence = annotated.get(entry);
        String coverage = evidence == null ? "" : evidence.entryAnnotation() ? "entry" : "body";
        Set<String> callers = new TreeSet<>();
        Set<String> otherSites = new TreeSet<>();
        var refs = currentProgram.getReferenceManager().getReferencesTo(entry);
        while (refs.hasNext()) {
            var ref = refs.next();
            Address from = ref.getFromAddress();
            if (ref.getReferenceType().isFlow()) {
                Function caller = getFunctionContaining(from);
                if (caller != null) {
                    if (!caller.getEntryPoint().equals(entry)) callers.add(caller.getEntryPoint().toString());
                    continue;
                }
            }
            otherSites.add(from.toString());
        }
        var block = currentProgram.getMemory().getBlock(entry);
        out.write(String.join("\t", entry.toString(), function.getName(true), block == null ? "" : block.getName(),
            Long.toString(function.getBody().getNumAddresses()), analysis, entryPoints.contains(entry) ? "yes" : "",
            coverage, evidence == null ? "" : String.join(",", evidence.subjects()),
            Integer.toString(upstream.getOrDefault(entry, 0)), String.join(",", callers), String.join(",", otherSites)));
        out.newLine();
    }
}
