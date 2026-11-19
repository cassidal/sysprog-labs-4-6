namespace Sysprog.App;

public static class Samples
{
    public const string DefaultSample = """
            PROG  START   100
                JMP     L1
            B1  WORD    40
            B3  BYTE    C"Hello!"
            B4  BYTE    12
            L1  LOADR1  B1
                LOADR2  B4
                ADD     R1  R2
                SAVER1  B1
                INT     200
                END
            """;

    public const string ForwardReferencesSample = """
            PROG  START   1000
                LOADR1  X
                LOADR2  Y
                CALL    SUBR
                SAVER1  X
                JMP     FIN
            SUBR  ADD     R1  R2
                SAVER1  Y
                RET
            FIN   INT     33
            X   WORD    5
            Y   WORD    7
                END
            """;

    public const string AllDirectivesSample = """
            PROG  START   1000
            A1  RESB    10
            A2  RESW    20
            B1  WORD    4096
            B2  BYTE    X"2F4C008A"
            B3  BYTE    C"Hello world"
            B4  BYTE    128
            L1  LOADR1  B1
                LOADR2  B4
                ADD     R1  R2
                SAVER1  A2
                INT     200
                END     L1
            """;

    public const string AllCommandsSample = """
            MAIN  START   2000
            BEGIN CALL    SUBR
                INT     33
            SUBR  LOADR1  X1
                LOADR2  X2
                MUL     R1  R2
                SUB     R1  R2
                SAVER1  RES
                RET
            X1  WORD    7
            X2  WORD    3
            RES RESW    1
                END     BEGIN
            """;

    public const string DuplicateLabelSample = """
            PROG  START   100
                JMP     L1
            B1  WORD    40
            B1  BYTE    12
            L1  LOADR1  B1
                END
            """;

    public const string UnknownCommandSample = """
            PROG  START   100
            L1  LOADR1  B1
                MOV     R1  R2
            B1  WORD    40
                END
            """;

    public const string NoEndSample = """
            PROG  START   100
            L1  LOADR1  B1
            B1  WORD    40
            """;

    public const string TextAfterEndSample = """
            PROG  START   100
            L1  LOADR1  B1
            B1  WORD    40
                END
                JMP     L1
            """;

    public const string UndefinedLabelSample = """
            PROG  START   100
            L1  LOADR1  B1
                JMP     L9
                CALL    L9
            B1  WORD    40
                END
            """;

    public const string RelativeAddressingSample = """
            PROG  START   100
            L1  LOADR1  [B1]
            B1  WORD    40
                END
            """;

    public static IReadOnlyDictionary<string, string> All { get; } = new Dictionary<string, string>
    {
        ["По умолчанию (без ошибок)"] = DefaultSample,
        ["Много ссылок вперёд (без ошибок)"] = ForwardReferencesSample,
        ["Все директивы (без ошибок)"] = AllDirectivesSample,
        ["Все команды ТКО (без ошибок)"] = AllCommandsSample,
        ["Ошибка: повторная метка"] = DuplicateLabelSample,
        ["Ошибка: неизвестная команда"] = UnknownCommandSample,
        ["Ошибка: нет END"] = NoEndSample,
        ["Ошибка: текст после END"] = TextAfterEndSample,
        ["Ошибка: метка не определена"] = UndefinedLabelSample,
        ["Ошибка: [метка] в абсолютном формате"] = RelativeAddressingSample,
    };
}
