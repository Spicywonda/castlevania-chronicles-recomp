"""Attach desktop menu input and pause hooks to the USA build."""
from pathlib import Path

path = Path(__file__).resolve().parents[1] / 'generated/boot.cs'
source = path.read_text()
def insert(anchor, extra):
    global source
    if source.count(anchor) != 1:
        raise ValueError('Unexpected options layout: ' + anchor)
    if anchor + extra not in source:
        source = source.replace(anchor, anchor + extra)

import re
for first, confirm, page in [
    ('5AA8','5B84','Letters'), ('66B0','66B0','Records'),
    ('C244','C244','Position'),
    ('55AC','5614','SaveList'), ('5914','5A3C','EmptySlot'),
    ('5C98','5DC0','DeleteSlot'), ('62B8','639C','TimeAttack'),
    ('DBDC','DC0C','LoadDialog'), ('E1B8','E1E8','SaveDialog'),
    ('E3D0','E400','Overwrite'), ('E558','E588','SaveDialog'),
    ('73F4','7478','Continue'), ('17D8','188C','Mode'),
    ('0C90','0CCC','TwoChoices'), ('4344','4438','Settings'),
    ('9954','99A8','Extras'), ('A25C','A398','Artwork'),
    ('8AA8','8C0C','Bonus'), ('6ED8','6F9C','Choices')
]:
    buttons = {'Letters': ['5AE0','5B18','5B84','5B94'], 'Settings': ['4438','44BC'], 'Records': ['66B0','66E4'], 'Position': ['C244','C274','C2A4','C2D0','C330']}
    for address in dict.fromkeys([first]+buttons.get(page,[confirm])):
        pattern = rf'        c.RA = 0x8010{address}u;[^\n]*\n        CastlevaniaChronicles_main.func_80014388\(c, m\);'
        calls = set(re.findall(pattern, source))
        if not calls:
            raise ValueError(f'Missing menu input at {address}')
        for call in calls:
            if address == first:
                prefix = f'        Chronicles.DesktopMenus.BeginList(c, m, Chronicles.DesktopMenus.Page.{page}, 0x{confirm});\n'
                if prefix + call not in source:
                    source = source.replace(call, prefix + call)
            if address != first or confirm == first or page == 'Letters':
                suffix = f'\n        Chronicles.DesktopMenus.ConfirmList(c, m, 0x{address});'
                if call + suffix not in source:
                    source = source.replace(call, call + suffix)

insert('        L80107850: ;', '\n        Chronicles.DesktopMenus.Title(m);')
for routine, page in [('801091BC', 'Special'), ('8010BC58', 'Arrange')]:
    signature = f'    public static void func_{routine}(CpuContext c, IMemory m)\n    {{'
    insert(signature, f'\n        Chronicles.DesktopMenus.Submenu(m, Chronicles.DesktopMenus.Page.{page});')
insert('        L8010B10C: ;', '\n        if (Chronicles.GameOptions.Handle(m)) goto RecompDrawMenu;')
insert('        Dispatcher.Call(c, m, 0x8010B1DCu);', '\n        RecompDrawMenu: ;')
insert('        L8010B8D8: ;', '''
        if (Chronicles.GameOptions.Open)
        {
            Chronicles.GameOptions.Draw(c, m);
            goto L8010BB80;
        }''')
def after_call(ra, code):
    start = source.index('        c.RA = 0x' + ra + 'u;')
    end = source.index('\n', source.index('\n', start) + 1)
    insert(source[start:end], code)

after_call('8010BA6C', '\n        Chronicles.GameOptions.Draw(c, m);')
after_call('8010BAB4', '\n        if (Chronicles.GameOptions.Selected) goto L8010BB80;')
anchor = '        c.RA = 0x8010BA6Cu;'
if source.count(anchor) != 1: raise ValueError('Missing ADJUST DISPLAY')
guard = '        if (Chronicles.GameOptions.Selected) c.A3 = 0;\n'
if guard + anchor not in source: source = source.replace(anchor, guard + anchor)
if source != path.read_text(): path.write_text(source)

path = path.with_name('main.cs')
source = path.read_text()
def before(anchor, statement):
    global source
    if source.count(anchor) != 1:
        raise ValueError('Unexpected pause layout: ' + anchor)
    if statement + anchor not in source:
        source = source.replace(anchor, statement + anchor)

before('        L80018348: ;', '        Chronicles.GameOptions.BeginPause();\n')
after_call('80018350', '\n        c.V0 = Chronicles.GameOptions.PauseInput(c.V0);')
before('        L800183D4: ;', '        Chronicles.GameOptions.EndPause();\n')
if source != path.read_text(): path.write_text(source)
