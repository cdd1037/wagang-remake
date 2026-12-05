// Load the recovered service bytes into the imported PE before analysis.
//@category Wagang

import ghidra.app.script.GhidraScript;
import ghidra.program.model.symbol.SourceType;
import java.nio.file.Files;
import java.nio.file.Path;
import java.util.Arrays;

public class WagangLoadMp3Service extends GhidraScript {
    @Override
    public void run() throws Exception {
        Path directory = Path.of(getScriptArgs()[0]);
        byte[] image = Files.readAllBytes(directory.resolve("mp3serv-unpacked.bin"));
        var memory = currentProgram.getMemory();
        var unpacked = memory.getBlock("UPX0");
        var packed = memory.getBlock("UPX1");
        if (image.length != 0x13000 || unpacked.getStart().getOffset() != 0x401000L
                || packed.getStart().getOffset() != 0x40b000L) {
            throw new IllegalStateException("Unexpected MP3 service image layout");
        }
        memory.convertToInitialized(unpacked, (byte) 0);
        memory.setBytes(toAddr(0x401000L), Arrays.copyOfRange(image, 0x1000, 0x11660));
        memory.split(memory.getBlock(toAddr(0x401000L)), toAddr(0x40a000L));
        memory.getBlock(toAddr(0x401000L)).setName("unpacked_code");
        memory.getBlock(toAddr(0x401000L)).setExecute(true);
        memory.getBlock(toAddr(0x40a000L)).setName("unpacked_import_slots");
        memory.getBlock(toAddr(0x40a000L)).setExecute(false);
        memory.split(packed, toAddr(0x411660L));
        packed.setName("unpacked_data");
        packed.setExecute(false);
        memory.getBlock(toAddr(0x411660L)).setName("packing_stub");
        var symbols = currentProgram.getSymbolTable();
        for (String line : Files.readAllLines(directory.resolve("mp3serv-imports.tsv"))) {
            String[] fields = line.split("\t");
            var address = toAddr(Long.parseLong(fields[0], 16));
            symbols.createLabel(address, "ptr_" + fields[1].replace('.', '_') + "_" + fields[2],
                SourceType.IMPORTED);
        }
        symbols.addExternalEntryPoint(toAddr(0x402f3cL));
        symbols.addExternalEntryPoint(toAddr(0x401d6bL));
    }
}
