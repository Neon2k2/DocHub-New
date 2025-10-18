# File Discovery Feature Guide

## 🔍 **Automatic File Discovery**

The DocHub Agent now includes an intelligent file discovery system that can automatically find and fetch files from your local directory based on your commands!

## 🚀 **How It Works**

### **Before (Manual Upload):**
```
User: "Send experience letters to employees"
→ User must manually upload Excel file and template
→ User must remember file locations
→ Multiple steps required
```

### **After (Automatic Discovery):**
```
User: "Send experience letters to employees"
→ AI searches your local directories
→ Finds relevant files automatically
→ Shows preview and asks for confirmation
→ Executes with your approval
```

## 📁 **What Files Are Discovered**

The AI agent searches for these types of files:

### **Employee Data Files**
- **Patterns:** `*employee*`, `*staff*`, `*personnel*`, `*roster*`, `*directory*`
- **Extensions:** `.xlsx`, `.xls`, `.csv`
- **Example files:** `employees.xlsx`, `staff_directory.xls`, `personnel_roster.csv`

### **Document Templates**
- **Patterns:** `*template*`, `*letter*`, `*document*`, `*contract*`, `*offer*`, `*experience*`
- **Extensions:** `.docx`, `.doc`
- **Example files:** `experience_letter_template.docx`, `offer_letter.docx`, `contract_template.doc`

### **Signature Images**
- **Patterns:** `*signature*`, `*sign*`
- **Extensions:** `.jpg`, `.jpeg`, `.png`, `.pdf`
- **Example files:** `signature.png`, `digital_sign.jpg`, `signature.pdf`

### **Additional Attachments**
- **Patterns:** `*attachment*`, `*document*`, `*file*`
- **Extensions:** `.pdf`, `.docx`, `.doc`, `.jpg`, `.jpeg`, `.png`
- **Example files:** `company_policy.pdf`, `benefits_document.docx`

## 🔍 **Search Locations**

The AI searches these directories (in order of priority):

1. **Documents folder** (`~/Documents`)
2. **Desktop** (`~/Desktop`)
3. **Downloads** (`~/Downloads`)
4. **Work folders** (`~/Documents/Work`, `~/Documents/HR`)
5. **Employee folders** (`~/Documents/Employees`)
6. **Template folders** (`~/Documents/Templates`)
7. **Upload folders** (`./uploads`, `./documents`)

## 💬 **Example Interactions**

### **Experience Letters**
```
User: "Send experience letters to all employees"

AI Agent:
🔍 File Discovery Results

I found relevant files in your local directories for your request: "Send experience letters to all employees"

Files Found:
Employee Data: 2 files found
  • employees_2024.xlsx (2.3 MB)
  • staff_directory.xls (1.8 MB)
Templates: 1 files found
  • experience_letter_template.docx (0.5 MB)

Action Preview:
Generate 1 type(s) of documents for 2 employee(s) and send via email

Selected Files:
• Employee Data: employees_2024.xlsx (2.3 MB)
• Templates: experience_letter_template.docx (0.5 MB)

Recipients:
Recipients: 25 employees
Sample emails: john.doe@company.com, jane.smith@company.com, mike.wilson@company.com

⚠️ Confirmation Required:
This action will process the files and send emails. Do you want to proceed?

To confirm, reply with: "Yes, proceed" or "Confirm"
To cancel, reply with: "No" or "Cancel"
```

### **Offer Letters**
```
User: "Create offer letters for new hires"

AI Agent:
🔍 File Discovery Results

I found relevant files in your local directories for your request: "Create offer letters for new hires"

Files Found:
Employee Data: 1 files found
  • new_hires_january.xlsx (1.2 MB)
Templates: 2 files found
  • offer_letter_template.docx (0.4 MB)
  • contract_template.docx (0.6 MB)

Action Preview:
Generate 2 type(s) of documents for 1 employee(s) and send via email

Selected Files:
• Employee Data: new_hires_january.xlsx (1.2 MB)
• Templates: offer_letter_template.docx (0.4 MB)

Recipients:
Recipients: 8 employees
Sample emails: sarah.jones@company.com, david.brown@company.com, lisa.garcia@company.com

⚠️ Confirmation Required:
This action will process the files and send emails. Do you want to proceed?
```

## ✅ **Confirmation Process**

### **To Confirm:**
- Reply with: `"Yes, proceed"`
- Reply with: `"Confirm"`
- Reply with: `"Go ahead"`
- Reply with: `"Yes"`

### **To Cancel:**
- Reply with: `"No"`
- Reply with: `"Cancel"`
- Reply with: `"Stop"`

### **After Confirmation:**
```
AI Agent:
🚀 Executing confirmed action...

✅ Employee Data Processed: Excel file processed successfully. Excel ID: 12345
✅ Template Uploaded: Template uploaded successfully. Template ID: 67890
✅ Emails Sent: Successfully sent 25 experience letters to employees

🎉 Action completed successfully!
```

## 🎯 **Smart File Selection**

The AI automatically selects the **best files** based on:

1. **File recency** (newest files first)
2. **File size** (appropriate size for the task)
3. **File naming** (most relevant names)
4. **File type** (correct extensions)

## 🔧 **Customization Options**

### **Add Custom Search Directories**
Edit the search directories in `file_discovery_agent.py`:

```python
self.search_directories = [
    "~/Documents",
    "~/Desktop", 
    "~/Downloads",
    "~/Documents/Work",
    "~/Documents/HR",
    "~/Documents/Employees",
    "~/Documents/Templates",
    "~/MyCustomFolder",  # Add your custom folder
    "./uploads",
    "./documents"
]
```

### **Add Custom File Patterns**
```python
self.file_patterns = {
    "custom_documents": {
        "patterns": ["*custom*", "*special*"],
        "extensions": [".pdf", ".docx"],
        "description": "Custom document files"
    }
}
```

## 🛡️ **Security & Privacy**

- **Local Search Only:** Files are searched locally, not uploaded to cloud
- **User Control:** All actions require explicit confirmation
- **File Validation:** Only allowed file types are processed
- **Preview First:** Users see exactly what will happen before confirmation

## 🚨 **Troubleshooting**

### **No Files Found**
```
AI Agent:
🔍 File Discovery Results

I searched for relevant files in your common directories but couldn't find any files that match your request.

What I was looking for:
Employee Data: 0 files found
Templates: 0 files found

To help me find the right files, you can:
1. Upload the files directly to the chat
2. Tell me the specific file names or locations
3. Use commands like "send experience letters using employees.xlsx and template.docx"
```

### **Wrong Files Selected**
- Reply with: `"Use different files"` or `"Cancel"`
- Upload the correct files directly to the chat
- Specify file names in your command

### **File Access Issues**
- Ensure files are in accessible directories
- Check file permissions
- Try moving files to Documents or Desktop folder

## 🎉 **Benefits**

1. **🚀 Faster Workflow:** No need to manually find and upload files
2. **🧠 Smart Discovery:** AI finds the right files automatically
3. **👀 Preview First:** See exactly what will happen before confirming
4. **🛡️ Safe Execution:** All actions require explicit confirmation
5. **📁 Organized:** Works with your existing file organization
6. **🔄 Flexible:** Can still upload files manually if needed

The file discovery feature makes DocHub Agent truly intelligent - it can understand your intent, find the right files, and execute complex workflows with minimal user input!

