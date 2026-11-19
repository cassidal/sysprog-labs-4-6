package sysprog.app;

import java.awt.*;
import java.awt.image.BufferedImage;
import java.nio.file.Path;
import java.util.*;
import java.util.List;
import javax.imageio.ImageIO;
import javax.swing.*;
import javax.swing.table.DefaultTableModel;
import org.junit.jupiter.api.Test;
import org.junit.jupiter.api.condition.EnabledIfSystemProperty;
import static org.junit.jupiter.api.Assertions.*;
import sysprog.shared.Assembler;
import sysprog.shared.helpers.Parser;

@EnabledIfSystemProperty(named = "sysprog.ui", matches = "true")
class UiTest {
    private static Object field(Object frame, String name) throws Exception {
        var field = frame.getClass().getDeclaredField(name);
        field.setAccessible(true);
        return field.get(frame);
    }
    private static List<String> code(JTable table) {
        var result = new ArrayList<String>();
        for (int row = 0; row < table.getRowCount(); row++) {
            var values = new ArrayList<String>();
            for (int column = 0; column < table.getColumnCount(); column++) {
                var value = table.getValueAt(row, column);
                if (value != null && !value.toString().isEmpty()) values.add(value.toString());
            }
            result.add(String.join(" ", values));
        }
        return result;
    }
    @Test void examplesEditsStepsAndTables() throws Exception {
        var failure = new Throwable[1];
        SwingUtilities.invokeAndWait(() -> {
            MainWindow frame = null;
            try {
                frame = new MainWindow();
                frame.setExtendedState(JFrame.NORMAL);
                frame.setSize(1450, 900);
                frame.setVisible(true);
                var source = (JTable) field(frame, "source");
                var commands = (JTable) field(frame, "commands");
                var output = (JTable) field(frame, "objectCode");
                var errors = (JTextArea) field(frame, "errors");
                var samples = (JComboBox<?>) field(frame, "samples");
                var run = (JButton) field(frame, "run");
                var step = (JButton) field(frame, "step");
                var reset = (JButton) field(frame, "reset");
                assertEquals(4, source.getColumnCount());
                assertEquals(3, commands.getColumnCount());
                assertFalse(output.isCellEditable(0, 0));
                for (var sample : Samples.ALL.entrySet()) {
                    samples.setSelectedItem(sample.getKey());
                    var reference = new Assembler();
                    reference.reset(Parser.parseCode(sample.getValue()));
                    String error = null;
                    try { reference.run(); } catch (RuntimeException ex) { error = ex.getMessage(); }
                    run.doClick();
                    assertEquals(error == null, errors.getText().isEmpty(), sample.getKey());
                    assertEquals(reference.getObjectCode(), code(output), sample.getKey());
                    assertFalse(step.isEnabled());
                    assertEquals(error == null, ((JButton) field(frame, "save")).isEnabled());
                }
                var modes = (JComboBox<?>) field(frame, "mode");
                for (var mode : sysprog.shared.AddressingMode.values()) {
                    modes.setSelectedItem(mode);
                    for (var sample : Samples.ALL.entrySet()) {
                        if (!sample.getValue().equals(Samples.DIRECT_SAMPLE) && !sample.getValue().equals(Samples.RELATIVE_SAMPLE)) continue;
                        samples.setSelectedItem(sample.getKey());
                        var reference = new Assembler();
                        reference.reset(Parser.parseCode(sample.getValue()));
                        reference.setAddressingMode(mode);
                        String error = null;
                        try { reference.run(); } catch (RuntimeException ex) { error = ex.getMessage(); }
                        run.doClick();
                        assertEquals(error == null, errors.getText().isEmpty(), mode + " " + sample.getKey());
                        assertEquals(reference.getObjectCode(), code(output));
                    }
                }
                modes.setSelectedItem(sysprog.shared.AddressingMode.MIXED);
                samples.setSelectedIndex(0);
                ((DefaultTableModel) source.getModel()).insertRow(0, new Object[]{"", "", "", ""});
                step.doClick();
                assertEquals(1, output.getRowCount());
                var color = source.prepareRenderer(source.getCellRenderer(2, 0), 2, 0).getBackground();
                assertEquals(new Color(255, 236, 140), color);
                reset.doClick();
                assertEquals(0, output.getRowCount());
                // The active editor is committed by execution, including after a completed run.
                run.doClick();
                assertFalse(run.isEnabled());
                assertTrue(source.editCellAt(1, 2));
                ((JTextField) source.getEditorComponent()).setText("1");
                assertTrue(run.isEnabled());
                run.doClick();
                assertEquals("1", source.getValueAt(1, 2));
                assertFalse(errors.getText().isEmpty());
                samples.setSelectedIndex(1);
                step.doClick();
                step.doClick();
                frame.validate();
                String screenshot = System.getProperty("sysprog.screenshot");
                if (screenshot != null) {
                    var image = new BufferedImage(frame.getWidth(), frame.getHeight(), BufferedImage.TYPE_INT_RGB);
                    var graphics = image.createGraphics();
                    frame.paint(graphics); graphics.dispose();
                    ImageIO.write(image, "png", Path.of(screenshot).toFile());
                }
            } catch (Throwable ex) { failure[0] = ex; }
            finally { if (frame != null) frame.dispose(); }
        });
        if (failure[0] != null) throw new AssertionError(failure[0]);
    }
}
