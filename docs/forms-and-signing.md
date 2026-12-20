# Forms and signing

[User guide](../README.md#user-guide)

Choose **Fill & Sign** on the tool bar.

![Fill & Sign mode over a form](images/fill-and-sign.png)

## Fill in a form

Click a field and type. Tab goes to the next field and Shift+Tab to the one before. Space ticks a box. Save the document when you finish.

- Fields you can fill in are tinted. Choose the colour in Preferences.
- Misspelled words are underlined. Right-click one for corrections.
- Common calculations and formats work.

## Type on a page

Click anywhere else on the page and type. This suits a printed form that has no fields.

- The app outlines the lines, boxes and letter boxes it finds. Click one to type text fitted to it. A row of letter boxes takes one letter a box.
- Hold Alt and click to place text freely.
- The format bar sets the font, size, bold, italic, underline, alignment, colour and spacing. **Text properties** has everything in one window.
- Double-click text, or press F2, to change it. Drag it to move it.

Fonts are saved in the PDF with only the letters used. Some fonts do not allow this. They are hidden unless you turn on **Show fonts that can only preview** in Preferences; the saved text then uses the closest built-in font.

## Add your signature

1. Choose **Signature** or **Initials**.
2. Type it, draw it, or choose a picture. **Remove the white paper** clears the background of a photo or scan.
3. Click where it goes. Plus and minus change its size, and Enter puts it down.

![The signature window with a typed name](images/signature.png)

**Remember it on this computer** keeps it for next time. You can forget it in the same window.

## Sign with a certificate

A signature drawn on the page is only a mark. A certificate signature lets others check who signed, and whether the file changed since.

- **Sign with a certificate** signs a copy with your `.p12` or `.pfx` file. RSA and elliptic curve certificates both work.
- **Document → Signatures → Sign with External Signer** is for a key kept on a hardware token or with a signing service. The app never sees the private key.
- **Check the Signatures** lists every signature and says whether it is valid.
- **Add Validation Data or Timestamp** stores what a signature needs to be checked after its certificate expires.

Set a timestamp server in **Preferences → Documents** to record a trusted time when you sign.

## Make a form

**Tools → Forms** turns a page into a form:

- **Detect Fillable Fields on This Page** finds the lines and boxes of a printed form and suggests fields for them.
- **Add a Field** adds a text field, tick box, radio buttons, drop-down list, list box, button, or a box to sign.
- Make a picked field required or read-only, or remove it.
- **Edit Field Tab Order on This Page** sets the order that Tab follows.

## Move answers in and out

Load answers from an FDF or XFDF file, or save them as either. **Combine Form Responses into CSV** puts the answers of many filled forms in one table.
