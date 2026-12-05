// Apply or verify the local Wagang research notes in a Ghidra program.
//@category Wagang

import ghidra.app.script.GhidraScript;
import ghidra.program.model.address.Address;
import ghidra.program.model.listing.Bookmark;
import ghidra.program.model.listing.BookmarkType;
import ghidra.program.model.listing.CommentType;
import ghidra.program.model.listing.Function;
import ghidra.program.model.symbol.Reference;
import ghidra.program.model.symbol.RefType;
import ghidra.program.model.symbol.SourceType;
import ghidra.program.model.symbol.Symbol;
import ghidra.program.model.symbol.SymbolType;
import java.nio.file.Files;
import java.nio.file.Path;
import java.security.MessageDigest;
import java.util.ArrayList;
import java.util.HashMap;
import java.util.HashSet;
import java.util.HexFormat;
import java.util.List;

public class WagangResearch extends GhidraScript {
    private static final String START = "[Wagang research]\n";
    private static final String END = "\n[/Wagang research]";
    private static final String SOURCE_BOOKMARK = "Wagang upstream / source";
    private static final String LEGACY_HISTORY_BOOKMARK = "Wagang upstream / history";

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
        if (program.equals("mp3serv.dat")) {
            byte[] recovered = new byte[0x10660];
            int read = currentProgram.getMemory().getBytes(toAddr(0x401000L), recovered);
            String imageDigest = HexFormat.of().formatHex(MessageDigest.getInstance("SHA-256").digest(recovered));
            if (read != recovered.length
                    || !imageDigest.equals("5698ad097835b23d290652760f986096198591c0de7b94336b3e7de32174ced1")) {
                throw new IllegalStateException("MP3 service recovered image is missing or changed");
            }
        }
        var seen = new HashSet<Address>();
        var oldNames = new HashMap<Address, String>();
        var renames = Files.readAllLines(root.resolve("superseded-symbols.tsv"));
        for (String row : renames.subList(1, renames.size())) {
            String[] fields = row.split("\t", -1);
            if (fields[0].equals(program) &&
                    oldNames.put(toAddr(Long.decode(fields[1])), fields[2]) != null) {
                throw new IllegalStateException("Duplicate old research name at " + fields[1]);
            }
        }
        int bookmarkCount, uiReferenceCount;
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
                    applyRow(address, fields, oldNames.get(address), apply);
                }
            }
            if (seen.isEmpty()) throw new IllegalStateException("No annotations for " + program);
            bookmarkCount = processBookmarks(root.resolve("upstream-bookmarks.tsv"), program, apply);
            uiReferenceCount = processUiReferences(root.resolve("ui-references.tsv"), program, seen, apply);
        } catch (Exception error) {
            if (apply) currentProgram.setTemporary(true);
            throw error;
        }
        if (apply && program.equals("wagan.wa")) {
            var entries = new java.util.ArrayList<String>();
            for (Function function : currentProgram.getFunctionManager().getFunctions(true)) {
                entries.add(Long.toHexString(function.getEntryPoint().getOffset()));
            }
            Files.write(root.resolve(".work/wagan-function-starts.txt"), entries);
        }
        String summary = mode + "\t" + program + "\t" + digest + "\t" + seen.size() + "\t" + bookmarkCount + "\t" + uiReferenceCount;
        Files.writeString(report, summary + "\n");
        println(summary);
    }

    // Resource IDs in PUSH instructions and template tables aren't PE pointers.
    // Mnemonic references leave the disassembler's operand references and scalar display intact.
    private int processUiReferences(Path table, String program, HashSet<Address> annotated, boolean apply) throws Exception {
        var refs = currentProgram.getReferenceManager();
        var entries = new HashSet<String>();
        try (var lines = Files.newBufferedReader(table)) {
            if (!"program\tfrom\tto".equals(lines.readLine())) throw new IllegalArgumentException("Invalid UI reference header");
            for (String row; (row = lines.readLine()) != null;) {
                String[] fields = row.split("\t", -1);
                if (fields.length != 3) throw new IllegalArgumentException("Invalid UI reference: " + row);
                if (!fields[0].equals(program)) continue;
                Address from = toAddr(Long.decode(fields[1])), to = toAddr(Long.decode(fields[2]));
                if (!entries.add(from + ":" + to) || !currentProgram.getMemory().contains(from) || !annotated.contains(to)) {
                    throw new IllegalArgumentException("Duplicate or unmapped UI reference: " + row);
                }
                Reference ref = refs.getReference(from, to, Reference.MNEMONIC);
                if (ref == null && apply) {
                    ref = refs.addMemoryReference(from, to, RefType.DATA, SourceType.USER_DEFINED, Reference.MNEMONIC);
                }
                if (ref == null || !RefType.DATA.equals(ref.getReferenceType())) {
                    throw new IllegalStateException("Missing or conflicting UI reference: " + row);
                }
            }
        }
        return entries.size();
    }

    private int processBookmarks(Path table, String program, boolean apply) throws Exception {
        var manager = currentProgram.getBookmarkManager();
        var expected = new HashSet<Address>();
        try (var lines = Files.newBufferedReader(table)) {
            if (!"program\tva\tcomment".equals(lines.readLine())) {
                throw new IllegalArgumentException("Unexpected bookmark columns: " + table);
            }
            for (String row; (row = lines.readLine()) != null;) {
                String[] fields = row.split("\t", -1);
                if (fields.length != 3 || fields[2].isEmpty()) throw new IllegalArgumentException("Invalid bookmark row: " + row);
                if (!fields[0].equals(program)) continue;
                Address address = toAddr(Long.decode(fields[1]));
                if (!currentProgram.getMemory().contains(address)) {
                    throw new IllegalStateException("Unmapped upstream bookmark: " + program + " " + address);
                }
                if (!expected.add(address)) {
                    throw new IllegalStateException("Duplicate upstream bookmark: " + address);
                }
                Bookmark bookmark = manager.getBookmark(address, BookmarkType.NOTE, SOURCE_BOOKMARK);
                if (bookmark == null || !fields[2].equals(bookmark.getComment())) {
                    if (!apply) throw new IllegalStateException("Missing or changed upstream bookmark: " + address);
                    manager.setBookmark(address, BookmarkType.NOTE, SOURCE_BOOKMARK, fields[2]);
                }
            }
        }
        var obsolete = new ArrayList<Bookmark>();
        var saved = manager.getBookmarksIterator(BookmarkType.NOTE);
        int count = 0;
        while (saved.hasNext()) {
            Bookmark bookmark = saved.next();
            String category = bookmark.getCategory();
            if (!SOURCE_BOOKMARK.equals(category) && !LEGACY_HISTORY_BOOKMARK.equals(category)) continue;
            if (SOURCE_BOOKMARK.equals(category) && expected.contains(bookmark.getAddress())) {
                count++;
            } else if (apply) {
                obsolete.add(bookmark);
            } else {
                throw new IllegalStateException("Unexpected upstream bookmark: " + bookmark.getAddress() + " " + category);
            }
        }
        if (count != expected.size()) throw new IllegalStateException("Incomplete upstream bookmark import for " + program);
        for (Bookmark bookmark : obsolete) manager.removeBookmark(bookmark);
        return count;
    }

    private void applyRow(Address address, String[] fields, String oldName, boolean apply) throws Exception {
        String kind = fields[2];
        String name = fields[3];
        var listing = currentProgram.getListing();
        String prior = listing.getComment(CommentType.PRE, address);
        boolean previouslyManaged = prior != null && prior.contains(START) && prior.contains(END);
        if (kind.equals("function")) {
            Function function = getFunctionAt(address);
            if (function == null && apply && getFunctionContaining(address) == null) {
                if (getInstructionAt(address) == null) disassemble(address);
                function = createFunction(address, name);
            }
            if (function == null) throw new IllegalStateException("Check function boundary: " + address);
            if (!name.equals(function.getName()) && apply &&
                    (function.getSymbol().getSource() != SourceType.USER_DEFINED ||
                     previouslyManaged && function.getName().equals(oldName))) {
                function.setName(name, SourceType.USER_DEFINED);
            }
            if (!name.equals(function.getName())) throw new IllegalStateException("Function name: " + address);
        } else if (kind.equals("label")) {
            var symbols = currentProgram.getSymbolTable();
            Symbol label = symbols.getGlobalSymbol(name, address);
            Symbol old = oldName == null ? null : symbols.getGlobalSymbol(oldName, address);
            if (old != null && previouslyManaged) {
                if (!apply || label != null || old.getSymbolType() != SymbolType.LABEL) {
                    throw new IllegalStateException("Obsolete research label: " + address);
                }
                old.setName(name, SourceType.USER_DEFINED);
                label = old;
            }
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
