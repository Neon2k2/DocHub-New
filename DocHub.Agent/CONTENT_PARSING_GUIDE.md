# Content Parsing & Intelligent Mapping Guide

## 🧠 **Intelligent File Content Analysis**

The DocHub Agent now includes advanced content parsing that can read file contents and automatically map files to employees based on the information found inside them!

## 🔍 **What It Can Read**

### **Excel Files (.xlsx, .xls)**
- **Employee data extraction**: Names, emails, employee IDs, departments
- **Automatic column mapping**: Recognizes common field names
- **Data normalization**: Cleans and standardizes employee information

### **PDF Files (.pdf)**
- **Text extraction**: Reads text content using PDF parsing
- **Employee information**: Extracts names, emails, IDs from document content
- **Pattern recognition**: Finds employee data using regex patterns

### **Word Documents (.docx)**
- **Document text**: Extracts text from paragraphs and tables
- **Structured data**: Reads information from document tables
- **Content analysis**: Identifies employee information in document content

### **Images (.jpg, .png, .pdf scans)**
- **OCR processing**: Uses Tesseract OCR to read text from images
- **Scanned documents**: Converts scanned payslips/documents to text
- **Text extraction**: Finds employee information in image content

## 🎯 **Intelligent Mapping Process**

### **Step 1: Content Analysis**
```
1. Parse Excel file → Extract employee list
2. Parse payslip files → Extract employee info from each file
3. Create mapping rules → Match files to employees
```

### **Step 2: Matching Strategy**
The agent uses multiple matching strategies in order of priority:

1. **Email Match** (Exact)
   - `john.doe@company.com` in payslip → matches employee with same email

2. **Employee ID Match** (Exact)
   - `EMP001` in payslip → matches employee with same ID

3. **Full Name Match** (Fuzzy)
   - `John Doe` in payslip → matches `John Doe` in employee data (90%+ similarity)

4. **First/Last Name Match** (Fuzzy)
   - `John` + `Doe` in payslip → matches employee with same first/last names

### **Step 3: Smart Grouping**
- Groups all payslips for each employee
- Creates personalized email packages
- Handles multiple files per employee

## 💬 **Example Interactions**

### **Payslips with Employee Data**
```
User: "Send experience letters and payslips to all employees"

AI Agent:
🔍 File Discovery Results

I found relevant files in your local directories for your request: "Send experience letters and payslips to all employees"

Files Found:
Employee Data: 1 files found
  • employees_2024.xlsx (2.3 MB)
Templates: 1 files found
  • experience_letter_template.docx (0.5 MB)
Attachments: 25 files found
  • payslip_jan_2024.pdf (0.8 MB)
  • payslip_feb_2024.pdf (0.9 MB)
  • payslip_mar_2024.pdf (0.7 MB)
  • ... and 22 more payslips

Action Preview:
Generate 1 type(s) of documents for 1 employee(s) and send via email

Selected Files:
• Employee Data: employees_2024.xlsx (2.3 MB)
• Templates: experience_letter_template.docx (0.5 MB)

Recipients:
Recipients: 25 employees
Sample recipients: john.doe@company.com, jane.smith@company.com, mike.wilson@company.com
Files mapped: 25/25 employees have matching files

Content Analysis:
✅ Employee Data: Parsed 25 employees
   Sample: Email: john.doe@company.com, Name: John Doe, ID: EMP001
✅ File Mappings: 25 employees have 75 matching files
   john.doe@company.com: payslip_jan_2024.pdf, payslip_feb_2024.pdf, payslip_mar_2024.pdf
   jane.smith@company.com: payslip_jan_2024.pdf, payslip_feb_2024.pdf, payslip_mar_2024.pdf
   mike.wilson@company.com: payslip_jan_2024.pdf, payslip_feb_2024.pdf, payslip_mar_2024.pdf

⚠️ Confirmation Required:
This action will process the files and send emails. Do you want to proceed?

To confirm, reply with: "Yes, proceed" or "Confirm"
```

### **Scanned Documents**
```
User: "Process these scanned payslips and send them to employees"

AI Agent:
🔍 File Discovery Results

Content Analysis:
✅ Employee Data: Parsed 15 employees
   Sample: Email: sarah.jones@company.com, Name: Sarah Jones, ID: EMP015
✅ File Mappings: 12 employees have 24 matching files
   sarah.jones@company.com: payslip_sarah_jan.pdf, payslip_sarah_feb.pdf
   david.brown@company.com: payslip_david_jan.pdf, payslip_david_feb.pdf
⚠️ Parsing Issues: 3 files had parsing errors
   • payslip_scan_001.pdf: OCR quality too low
   • payslip_scan_002.pdf: No employee information found
```

## 🔧 **Configuration Options**

### **OCR Settings**
```env
# Enable/disable OCR for images
OCR_ENABLED=true
OCR_LANGUAGE=eng
OCR_CONFIDENCE_THRESHOLD=60
```

### **Fuzzy Matching**
```env
# Fuzzy matching threshold (0-100)
FUZZY_MATCH_THRESHOLD=90
```

### **File Size Limits**
```env
# Maximum file size for content parsing
MAX_PARSE_FILE_SIZE_MB=10
```

## 🎯 **Supported File Patterns**

### **Employee Data Files**
- `*employee*`, `*staff*`, `*personnel*`, `*roster*`, `*directory*`
- Extensions: `.xlsx`, `.xls`, `.csv`

### **Payslip/Document Files**
- `*payslip*`, `*salary*`, `*wage*`, `*payment*`
- Extensions: `.pdf`, `.docx`, `.jpg`, `.png`

### **Template Files**
- `*template*`, `*letter*`, `*document*`, `*contract*`
- Extensions: `.docx`, `.doc`

## 🧠 **Content Extraction Patterns**

### **Email Patterns**
- `email: john.doe@company.com`
- `mail: jane.smith@company.com`
- `john.doe@company.com` (standalone)

### **Employee ID Patterns**
- `Employee ID: EMP001`
- `Emp ID: 12345`
- `Staff ID: STAFF001`

### **Name Patterns**
- `Name: John Doe`
- `Employee: Jane Smith`
- `John Doe` (standalone)
- `First Name: John, Last Name: Doe`

## 🚀 **Advanced Features**

### **Multi-File Support**
- Handles multiple payslips per employee
- Groups files by employee automatically
- Creates personalized email packages

### **Error Handling**
- Graceful fallback for parsing errors
- Clear error messages and suggestions
- Continues processing other files

### **Performance Optimization**
- Parallel file processing
- Caching of parsed content
- Batch processing for large datasets

## 🛡️ **Security & Privacy**

### **Local Processing**
- All content parsing happens locally
- No file contents sent to external services
- OCR processing on your machine

### **Data Protection**
- Temporary file cleanup after processing
- No persistent storage of parsed content
- Secure handling of sensitive information

## 🚨 **Troubleshooting**

### **OCR Issues**
```
⚠️ Parsing Issues: 2 files had parsing errors
   • payslip_scan_001.pdf: OCR quality too low
   • payslip_scan_002.pdf: No employee information found
```

**Solutions:**
- Ensure images are high quality (300+ DPI)
- Use clear, readable fonts
- Check file isn't corrupted
- Try converting PDF to image first

### **Mapping Issues**
```
Files mapped: 20/25 employees have matching files
```

**Solutions:**
- Check employee data has correct email/ID fields
- Verify payslip files contain employee information
- Use consistent naming conventions
- Check for typos in employee data

### **Performance Issues**
```
Error: File too large for content parsing
```

**Solutions:**
- Split large files into smaller chunks
- Use higher quality, smaller files
- Increase file size limits in configuration

## 🎉 **Benefits**

1. **🧠 Intelligent Mapping**: Automatically matches files to employees
2. **📄 Content Understanding**: Reads and understands file contents
3. **🔄 Batch Processing**: Handles multiple files efficiently
4. **🎯 Accurate Matching**: Uses multiple matching strategies
5. **🛡️ Error Recovery**: Graceful handling of parsing issues
6. **📊 Detailed Preview**: Shows exactly what will be sent to whom

The content parsing system makes DocHub Agent truly intelligent - it can understand the contents of your files and automatically create the right mappings, making complex document workflows simple and automated!

