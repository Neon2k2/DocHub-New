# OpenAI Integration Setup

## 🤖 AI Agent with OpenAI GPT

The DocHub Agent now includes an intelligent AI agent powered by OpenAI's GPT-4 model that can:

- **Understand natural language** requests
- **Analyze uploaded files** and their types
- **Create intelligent action plans** 
- **Execute complex workflows** automatically
- **Provide clear explanations** of what it's doing

## 🔧 Setup Instructions

### 1. Get OpenAI API Key

1. Go to [OpenAI Platform](https://platform.openai.com/)
2. Sign up or log in to your account
3. Navigate to API Keys section
4. Create a new API key
5. Copy the API key (starts with `sk-`)

### 2. Configure the Agent

Edit `DocHub.Agent/mcp-server/.env`:

```env
# Add your OpenAI API key
OPENAI_API_KEY=sk-your-actual-api-key-here
USE_AI_AGENT=true
```

### 3. Install OpenAI Dependencies

```bash
cd DocHub.Agent/mcp-server
pip install openai>=1.0.0
```

### 4. Restart the MCP Server

```bash
python run_server.py --http
```

## 🚀 How It Works

### Before (Rule-Based)
```
User: "Send experience letters to these employees"
Agent: [Simple keyword matching]
→ Basic file processing
→ Limited understanding
```

### After (AI-Powered)
```
User: "Send experience letters to these employees"
AI Agent: [GPT-4 Analysis]
→ Understands intent
→ Analyzes file types (Excel + Template)
→ Creates intelligent plan:
  1. Read and analyze Excel structure
  2. Process employee data
  3. Generate personalized letters
  4. Send emails with attachments
→ Executes plan step-by-step
→ Provides clear progress updates
```

## 🎯 Example Interactions

### Smart File Analysis
```
User: "Process this file and send letters"
[Uploads employees.xlsx]

AI Agent:
🤖 AI Agent Plan: I'll help you process the employee data and send letters. 
First, I'll analyze your Excel file to understand the structure and employee information.

Step 1: Analyze the structure of this Excel file
✅ Excel file analysis:
File: employees.xlsx
Sheet: Sheet1
Columns: 5
Rows: 25
Headers: Name, Email, Department, Position, StartDate

Step 2: Process this Excel file for letter generation
✅ Excel file processed successfully. Excel ID: 12345

Step 3: Send bulk emails to all employees
✅ Successfully initiated bulk email sending. Excel ID: 12345, Jobs created: 25
```

### Intelligent Workflow Planning
```
User: "Create offer letters for new hires and send them"
[Uploads new_hires.xlsx, offer_template.docx]

AI Agent:
🤖 AI Agent Plan: I'll create personalized offer letters for each new hire and send them via email.

Step 1: Analyze the structure of this Excel file
✅ Found 12 new hires with complete information

Step 2: Upload this template to DocHub
✅ Template uploaded successfully. Template ID: 67890

Step 3: Generate personalized offer letters for all employees
✅ Document generation initiated. Document ID: 54321

Step 4: Send bulk emails to all employees
✅ Successfully sent 12 offer letters to new hires
```

## 🧠 AI Capabilities

### Natural Language Understanding
- Understands complex requests
- Handles variations in phrasing
- Recognizes context and intent

### File Intelligence
- Analyzes file types automatically
- Understands file relationships (Excel + Template)
- Suggests appropriate actions based on content

### Workflow Planning
- Creates multi-step action plans
- Handles dependencies between steps
- Provides clear progress updates

### Error Handling
- Graceful fallback to rule-based processing
- Clear error messages and suggestions
- Automatic retry logic

## 💡 Advanced Features

### Context Awareness
The AI agent maintains context throughout the conversation and can:
- Reference previous actions
- Build on previous requests
- Suggest follow-up actions

### Smart Suggestions
```
User: "Show me my templates"
AI Agent: [Lists templates]
User: "Use the offer letter template"
AI Agent: "I see you want to use the offer letter template. Would you like me to:
1. Generate offer letters for specific employees?
2. Send bulk offer letters using Excel data?
3. Modify the template first?"
```

### Multi-Modal Understanding
The AI can understand:
- Text requests
- File uploads
- File types and content
- User intent from context

## 🔒 Security & Privacy

- **API Key Security**: Stored in environment variables
- **Data Privacy**: Files processed locally, only metadata sent to OpenAI
- **User Context**: Each request includes user authentication
- **Fallback Mode**: Works without OpenAI if API is unavailable

## 🎛 Configuration Options

```env
# Enable/disable AI agent
USE_AI_AGENT=true

# OpenAI model selection
OPENAI_MODEL=gpt-4

# Temperature for creativity (0.0 = deterministic, 1.0 = creative)
OPENAI_TEMPERATURE=0.1

# Maximum tokens for responses
OPENAI_MAX_TOKENS=2000
```

## 🚨 Troubleshooting

### API Key Issues
```
Error: OpenAI not available: Invalid API key
Solution: Check your API key in .env file
```

### Rate Limiting
```
Error: Rate limit exceeded
Solution: The AI agent will automatically fall back to rule-based processing
```

### Model Access
```
Error: Model gpt-4 not available
Solution: Change to gpt-3.5-turbo in configuration
```

## 🎉 Benefits

1. **Smarter Interactions**: Understands complex, natural language requests
2. **Better User Experience**: Clear explanations and progress updates
3. **Intelligent Planning**: Creates optimal workflows automatically
4. **Error Recovery**: Graceful handling of issues and edge cases
5. **Context Awareness**: Remembers conversation history and context

The AI agent transforms DocHub from a traditional UI-based system into an intelligent, conversational assistant that can handle complex document automation workflows with minimal user input!

