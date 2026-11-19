import java.nio.file.*;
import java.nio.charset.StandardCharsets;
import java.util.*;
import sysprog.shared.Assembler;
import sysprog.shared.AddressingMode;
import sysprog.shared.helpers.Parser;
import sysprog.shared.dto.CommandDto;

// Снимки состояния берутся из неизменённой Java-реализации, а не из C#.
public class Reference {
    static String json(Object value) {
        if (value == null) return "null";
        if (value instanceof Number || value instanceof Boolean) return value.toString();
        if (value instanceof List<?> list)
            return "[" + String.join(",", list.stream().map(Reference::json).toList()) + "]";
        StringBuilder result = new StringBuilder("\"");
        for (char c : value.toString().toCharArray()) {
            if (c == '"' || c == '\\') result.append('\\').append(c);
            else if (c < 32) result.append(String.format("\\u%04x", (int)c));
            else result.append(c);
        }
        return result.append('"').toString();
    }
    static String state(Assembler assembler, String error) {
        var symbols = assembler.getSymbolTable().stream().map(s -> Arrays.asList(
            s.name(), s.address(), s.pendingReferences(), s.external(), s.section())).toList();
        return "{\"Code\":" + json(assembler.getObjectCode()) + ",\"Symbols\":" + json(symbols)
            + ",\"NextLine\":" + assembler.getNextLine() + ",\"Finished\":" + assembler.isFinished()
            + ",\"Relocations\":" + json(assembler.getRelocationTable().stream().map(e -> Arrays.asList(e.address(), e.externalReference(), e.section())).toList())
            + ",\"Sections\":" + json(assembler.getSections().stream().map(e -> List.of(e.name(), e.length(), e.entryAddress())).toList())
            + ",\"ExternalReferences\":" + json(assembler.getExternalReferences())
            + ",\"ExternalReferenceSections\":" + json(assembler.getExternalReferenceSections())
            + ",\"CurrentSection\":" + json(assembler.getCurrentSection())
            + ",\"EntryAddress\":" + assembler.getEntryAddress() + ",\"Error\":" + json(error) + "}";
    }
    static String decode(String value) {
        return value.equals("-") ? null : new String(Base64.getDecoder().decode(value), StandardCharsets.UTF_8);
    }
    public static void main(String[] args) throws Exception {
        List<String> results = new ArrayList<>();
        for (String row : Files.readAllLines(Path.of(args[0]))) {
            String[] fields = row.split("\\t", -1);
            String name = decode(fields[0]), source = decode(fields[1]);
            String load = decode(fields[2]), table = decode(fields[3]), mode = decode(fields[4]);
            Assembler assembler = new Assembler();
            String setupError = null;
            var tokens = Parser.parseCode(source);
            try {
                if (table != null) assembler.setCommands(Parser.parseCommandTable(table));
                assembler.reset(tokens);
                assembler.setAddressingMode(AddressingMode.valueOf(mode));
            } catch (RuntimeException ex) { setupError = ex.getMessage(); }
            List<String> states = new ArrayList<>();
            states.add(state(assembler, setupError));
            if (setupError == null) {
                for (int i = 0; i < tokens.size() + 2; i++) {
                    String error = null;
                    try { assembler.step(); }
                    catch (RuntimeException ex) { error = ex.getMessage(); }
                    states.add(state(assembler, error));
                    if (error != null) {
                        try { assembler.step(); }
                        catch (RuntimeException ex) { states.add(state(assembler, ex.getMessage())); }
                        break;
                    }
                    if (assembler.isFinished()) {
                        assembler.step();
                        states.add(state(assembler, null));
                        break;
                    }
                }
            }
            var commands = assembler.getCommands().stream().map(CommandDto::from)
                .map(c -> List.of(c.name(), c.code(), c.length())).toList();
            results.add("{\"Name\":" + json(name) + ",\"Source\":" + json(source)
                + ",\"Load\":" + json(load) + ",\"Table\":" + json(table)
                + ",\"Mode\":" + json(mode) + ",\"Tokens\":" + json(tokens) + ",\"Commands\":" + json(commands)
                + ",\"States\":[" + String.join(",", states) + "]}");
        }
        Files.writeString(Path.of(args[1]), "[" + String.join(",\n", results) + "]\n");
    }
}
