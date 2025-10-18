# 🚀 DocHub Agent Setup & Testing Guide

## **Step 1: Environment Setup** ✅

The Python environment and dependencies are already installed!

## **Step 2: Configuration Setup**

### **Create .env File**
Create a `.env` file in `DocHub.Agent/mcp-server/` with the following content:

```env
# DocHub Agent Configuration

# OpenAI API Configuration
OPENAI_API_KEY=your_openai_api_key_here
OPENAI_MODEL=gpt-4
OPENAI_MAX_TOKENS=4000

# DocHub Backend Configuration
DOCHUB_API_BASE_URL=http://localhost:5000
DOCHUB_API_TIMEOUT=30

# MCP Server Configuration
MCP_SERVER_HOST=localhost
MCP_SERVER_PORT=8000
MCP_SERVER_DEBUG=true

# File Processing Configuration
TEMP_FILE_PATH=./temp_files
MAX_FILE_SIZE_MB=50
ALLOWED_FILE_TYPES=.xlsx,.xls,.pdf,.docx,.doc,.jpg,.jpeg,.png,.csv

# OCR Configuration (Optional - for image processing)
TESSERACT_PATH=
OCR_LANGUAGE=eng
OCR_ENABLED=true

# Logging Configuration
LOG_LEVEL=INFO
LOG_FILE=./logs/agent.log

# Security Configuration
JWT_SECRET_KEY=your_jwt_secret_key_here
JWT_ALGORITHM=HS256
JWT_EXPIRATION_HOURS=24
```

### **Update Configuration Values**
1. **Replace `your_openai_api_key_here`** with your actual OpenAI API key
2. **Replace `your_jwt_secret_key_here`** with a secure random string
3. **Update `DOCHUB_API_BASE_URL`** if your DocHub backend runs on a different port

## **Step 3: Start the MCP Server**

### **Option A: Using the Run Script**
```bash
cd DocHub.Agent/mcp-server
python run_server.py
```

### **Option B: Direct Python Command**
```bash
cd DocHub.Agent/mcp-server
python -m uvicorn src.server_http:app --host localhost --port 8000 --reload
```

The server will start on `http://localhost:8000`

## **Step 4: Start the React Frontend**

Open a new terminal and run:

```bash
cd DocHub.Agent/agent-ui
npm install
npm run dev
```

The frontend will start on `http://localhost:5173`

## **Step 5: Test the Complete Workflow**

### **Test 1: Basic Chat**
1. Open `http://localhost:5173` in your browser
2. Login with your DocHub credentials
3. Try: "Hello, what can you help me with?"

### **Test 2: File Upload Workflow**
1. **Upload Files**: Drag & drop or select:
   - `employees.xlsx` (employee data)
   - `experience_letter_template.docx` (template)
   - `payslip_jan_2024.pdf` (sample payslip)
   - `signature.png` (signature)

2. **Describe Intent**: 
   ```
   "Send experience letters to these users along with their payslips using this template and signature"
   ```

3. **Review Preview**: The AI will show:
   - File analysis results
   - Content parsing results
   - File mappings
   - Action preview

4. **Confirm**: Reply with "Yes, proceed" or "Confirm"

5. **Watch Execution**: The AI will process and send emails

## **Step 6: Troubleshooting**

### **Common Issues**

#### **OpenAI API Key Error**
```
Error: OpenAI API key not configured
```
**Solution**: Update your `.env` file with a valid OpenAI API key

#### **DocHub Backend Connection Error**
```
Error: Cannot connect to DocHub backend
```
**Solution**: 
1. Make sure your DocHub backend is running on `http://localhost:5000`
2. Update `DOCHUB_API_BASE_URL` in `.env` if different

#### **File Upload Error**
```
Error: File type not allowed
```
**Solution**: Check `ALLOWED_FILE_TYPES` in `.env` includes your file extension

#### **OCR Error**
```
Error: Tesseract not found
```
**Solution**: 
1. Install Tesseract OCR: https://github.com/tesseract-ocr/tesseract
2. Update `TESSERACT_PATH` in `.env` with the installation path
3. Or set `OCR_ENABLED=false` to disable OCR

### **Logs and Debugging**

#### **View Server Logs**
```bash
cd DocHub.Agent/mcp-server
tail -f logs/agent.log
```

#### **Enable Debug Mode**
Set `MCP_SERVER_DEBUG=true` in `.env` for detailed logging

## **Step 7: Production Deployment**

### **Environment Variables**
Set these in your production environment:
- `OPENAI_API_KEY`
- `DOCHUB_API_BASE_URL`
- `JWT_SECRET_KEY`
- `MCP_SERVER_HOST=0.0.0.0` (for external access)

### **Security Considerations**
1. Use strong JWT secret keys
2. Enable HTTPS in production
3. Set up proper CORS policies
4. Implement rate limiting
5. Use environment-specific configurations

## **🎉 You're Ready to Test!**

The DocHub Agent is now ready for testing. The enhanced file upload workflow will:

1. **Automatically categorize** uploaded files
2. **Read file contents** and extract employee data
3. **Intelligently map** attachments to employees
4. **Show comprehensive previews** before execution
5. **Require explicit confirmation** for safety
6. **Execute actions** with real-time feedback

Happy testing! 🚀

